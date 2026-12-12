using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FleetCheck.Application.Authorization;
using FleetCheck.Application.Common;
using FleetCheck.Application.Demo;
using FleetCheck.Application.Users;
using FleetCheck.Integration.Tests.Auth;
using Npgsql;

namespace FleetCheck.Integration.Tests.Users;

/// <summary>
/// specs/users.md, users of the own organisation (FR-U1 to FR-U3, FR-A4): the Org Admin creates users with a temporary
/// password, edits them and their roles, disables and enables them and resets their password; every rule of the
/// contract, and another organisation's user answered 404. Each test has its own organisations (<see cref="AuthTestData"/>):
/// in organisation A, OrgAdminA is the only Org Admin.
/// </summary>
public sealed class UserWriteTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
{
    private const string _path = "/api/users";
    private ApiFactory _factory = null!; // Set in InitializeAsync, which xUnit runs before each test.
    private HttpClient _client = null!; // As above.
    private AuthTestData _data = null!; // As above.

    public async Task InitializeAsync()
    {
        _factory = new ApiFactory(postgres.ConnectionString);
        _client = _factory.CreateClient(RefreshCookie.NoCookieJar);
        _data = await AuthTestData.CreateAsync(_factory, postgres.ConnectionString);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task TheOrgAdminCreatesAUserWithATemporaryPasswordTheyMustChange()
    {
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        var email = $"new-{Guid.NewGuid():N}@example.com";

        using var response = await SendAsync(HttpMethod.Post, _path, token, NewUser($"  {email.ToUpperInvariant()} ", SystemRoles.OrgUser));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<UserWithPasswordResponse>())!;
        Assert.Equal((email, "New Person", "021 555 0100", "Driver", "active"), (created.User.Email, created.User.DisplayName, created.User.Phone, created.User.JobTitle, created.User.Status));
        Assert.Equal([SystemRoles.OrgUser], created.User.Roles);
        Assert.True(created.User.MustChangePassword);
        Assert.Null(created.User.LastSignedInAt);
        Assert.Equal(16, created.TemporaryPassword.Length);
        Assert.Equal($"{_path}/{created.User.Id}", response.Headers.Location!.AbsolutePath);

        // They sign in with it, and are held to changing it first (FR-A1).
        var userToken = await SignInWithAsync(email, created.TemporaryPassword);
        using var vehicles = await SendAsync(HttpMethod.Get, "/api/vehicles", userToken);
        Assert.Equal(HttpStatusCode.Forbidden, vehicles.StatusCode);

        // The new user is in A only.
        using var fromB = await SendAsync(HttpMethod.Get, $"{_path}/{created.User.Id}", await AuthTestData.SignInAsync(_client, _data.OrgAdminB));
        Assert.Equal(HttpStatusCode.NotFound, fromB.StatusCode);
    }

    [Fact]
    public async Task AnEmailUsedInAnotherOrganisationOrByAPlatformUserIsRefusedOnEmail()
    {
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);

        using var otherOrganisation = await SendAsync(HttpMethod.Post, _path, token, NewUser(_data.OrgAdminB.Email, SystemRoles.OrgUser));
        using var platform = await SendAsync(HttpMethod.Post, _path, token, NewUser(_data.SuperAdmin.Email.ToUpperInvariant(), SystemRoles.OrgUser));

        foreach (var refused in new[] { otherOrganisation, platform })
        {
            Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
            Assert.Equal(["email"], await ErrorKeysAsync(refused));
        }
    }

    [Theory]
    [InlineData("platform-role")]
    [InlineData("no-roles")]
    [InlineData("unknown-role")]
    [InlineData("bad-email")]
    [InlineData("long-phone")]
    [InlineData("long-job-title")]
    public async Task EachInvalidFieldIsRefusedByItsName(string invalid)
    {
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        var email = $"x-{Guid.NewGuid():N}@example.com";
        object body = invalid switch
        {
            "platform-role" => new { email, displayName = "X", roles = new[] { SystemRoles.SuperAdmin } },
            "no-roles" => new { email, displayName = "X", roles = Array.Empty<string>() },
            "unknown-role" => new { email, displayName = "X", roles = new[] { "pilot" } },
            "bad-email" => new { email = "not-an-email", displayName = "X", roles = new[] { SystemRoles.OrgUser } },
            "long-phone" => new { email, displayName = "X", phone = new string('1', 31), roles = new[] { SystemRoles.OrgUser } },
            _ => new { email, displayName = "X", jobTitle = new string('j', 101), roles = new[] { SystemRoles.OrgUser } },
        };
        var expected = invalid switch
        {
            "bad-email" => "email",
            "long-phone" => "phone",
            "long-job-title" => "jobTitle",
            _ => "roles",
        };

        using var response = await SendAsync(HttpMethod.Post, _path, token, body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal([expected], await ErrorKeysAsync(response));
    }

    [Fact]
    public async Task ASharedOrgAdminGetsTheTestDomainAnswerForAnyOffDomainEmailUsedOrNot()
    {
        // FR-A4 and specs/users.md: the test-domain check comes first, so the public cannot probe for used emails.
        var shared = await AuthTestData.AddDemoAppUserAsync(_factory, _data.TenantA);
        var token = await AuthTestData.SignInAsync(_client, shared);

        using var used = await SendAsync(HttpMethod.Post, _path, token, NewUser(_data.OrgAdminB.Email, SystemRoles.OrgUser));
        using var unused = await SendAsync(HttpMethod.Post, _path, token, NewUser($"nobody-{Guid.NewGuid():N}@example.com", SystemRoles.OrgUser));
        using var onDomain = await SendAsync(HttpMethod.Post, _path, token, NewUser($"new-{Guid.NewGuid():N}@{DemoAccounts.Domain}", SystemRoles.OrgUser));

        Assert.Equal((HttpStatusCode.BadRequest, HttpStatusCode.BadRequest), (used.StatusCode, unused.StatusCode));
        var (usedText, unusedText) = (await ProblemTextAsync(used), await ProblemTextAsync(unused));
        Assert.Equal(usedText, unusedText);
        Assert.Contains(DemoAccounts.Domain, usedText, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Created, onDomain.StatusCode);
    }

    [Fact]
    public async Task TheOrgAdminEditsAUsersFieldsAndRoles()
    {
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        var read = await GetAsync(token, _data.OrgUserA.Id);

        using var response = await SendAsync(HttpMethod.Put, $"{_path}/{_data.OrgUserA.Id}", token, new
        {
            displayName = " Promoted User ",
            phone = " ",
            jobTitle = "Depot lead",
            roles = new[] { SystemRoles.OrgAdmin, SystemRoles.OrgUser, SystemRoles.OrgAdmin },
            rowVersion = read.RowVersion,
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var user = (await response.Content.ReadFromJsonAsync<UserResponse>())!;
        Assert.Equal(("Promoted User", null, "Depot lead"), (user.DisplayName, user.Phone, user.JobTitle));
        Assert.Equal([SystemRoles.OrgAdmin, SystemRoles.OrgUser], user.Roles);

        // Left out, the roles stay; a stale version is 409.
        using var keep = await SendAsync(HttpMethod.Put, $"{_path}/{_data.OrgUserA.Id}", token, new { displayName = "Kept Roles", rowVersion = user.RowVersion });
        Assert.Equal([SystemRoles.OrgAdmin, SystemRoles.OrgUser], (await keep.Content.ReadFromJsonAsync<UserResponse>())!.Roles);
        using var stale = await SendAsync(HttpMethod.Put, $"{_path}/{_data.OrgUserA.Id}", token, new { displayName = "Stale", rowVersion = user.RowVersion });
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
    }

    [Fact]
    public async Task AnOrgAdminCannotRemoveTheirOwnOrgAdminRoleDisableThemselvesOrResetTheirOwnPassword()
    {
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        var self = await GetAsync(token, _data.OrgAdminA.Id);

        using var demote = await SendAsync(HttpMethod.Put, $"{_path}/{self.Id}", token, new { displayName = self.DisplayName, roles = new[] { SystemRoles.OrgUser }, rowVersion = self.RowVersion });
        using var disable = await SendAsync(HttpMethod.Post, $"{_path}/{self.Id}/disable", token, new { rowVersion = self.RowVersion });
        using var reset = await SendAsync(HttpMethod.Post, $"{_path}/{self.Id}/reset-password", token, new { rowVersion = self.RowVersion });

        Assert.Equal(HttpStatusCode.BadRequest, demote.StatusCode);
        Assert.Equal(["roles"], await ErrorKeysAsync(demote));
        foreach (var refused in new[] { disable, reset })
        {
            Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
            var problem = await refused.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("urn:fleetcheck:problem:self-change", problem.GetProperty("type").GetString());
        }

        var after = await GetAsync(token, self.Id);
        Assert.Equal((self.RowVersion, false), (after.RowVersion, after.MustChangePassword));
        Assert.Equal([SystemRoles.OrgAdmin], after.Roles);
    }

    [Fact]
    public async Task AnEditCannotGrantAPlatformRole()
    {
        // FR-U2: on PUT as on POST, a platform role is 400 on roles, and the stored roles stay.
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        var read = await GetAsync(token, _data.OrgUserA.Id);

        using var response = await SendAsync(HttpMethod.Put, $"{_path}/{read.Id}", token, new
        {
            displayName = read.DisplayName,
            roles = new[] { SystemRoles.OrgUser, SystemRoles.SuperAdmin },
            rowVersion = read.RowVersion,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(["roles"], await ErrorKeysAsync(response));
        var after = await GetAsync(token, read.Id);
        Assert.Equal(read.RowVersion, after.RowVersion);
        Assert.Equal([SystemRoles.OrgUser], after.Roles);
    }

    [Fact]
    public async Task ASecondRoleEditFromTheSameReadIsAConflict()
    {
        // The roles live in their own table: a change to them alone must still move the user's version, or the second
        // edit below would overwrite the first unseen.
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        var read = await GetAsync(token, _data.OrgUserA.Id);

        using var first = await SendAsync(HttpMethod.Put, $"{_path}/{read.Id}", token, new { displayName = read.DisplayName, roles = new[] { SystemRoles.OrgAdmin }, rowVersion = read.RowVersion });
        using var second = await SendAsync(HttpMethod.Put, $"{_path}/{read.Id}", token, new { displayName = read.DisplayName, roles = new[] { SystemRoles.OrgUser }, rowVersion = read.RowVersion });

        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.Conflict), (first.StatusCode, second.StatusCode));
        Assert.Equal([SystemRoles.OrgAdmin], (await GetAsync(token, read.Id)).Roles);
    }

    [Fact]
    public async Task TheLastActiveOrgAdminCannotBeDisabledOrLoseTheRole()
    {
        // A second admin signs in, then is disabled in the table: their access token still works until it expires
        // (FR-A2, accepted), so they can act while OrgAdminA is the only active Org Admin.
        var second = await AuthTestData.AddNamedAppUserAsync(_factory, _data.TenantA, "Second Admin", SystemRoles.OrgAdmin);
        var token = await AuthTestData.SignInAsync(_client, second);
        await SetStatusInDatabaseAsync(second.Id, "Disabled");
        var last = await GetAsync(token, _data.OrgAdminA.Id);

        using var demote = await SendAsync(HttpMethod.Put, $"{_path}/{last.Id}", token, new { displayName = last.DisplayName, roles = new[] { SystemRoles.OrgUser }, rowVersion = last.RowVersion });
        using var disable = await SendAsync(HttpMethod.Post, $"{_path}/{last.Id}/disable", token, new { rowVersion = last.RowVersion });

        foreach (var refused in new[] { demote, disable })
        {
            Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
            var problem = await refused.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("urn:fleetcheck:problem:last-org-admin", problem.GetProperty("type").GetString());
        }

        var after = await GetAsync(token, last.Id);
        Assert.Equal("active", after.Status);
        Assert.Equal([SystemRoles.OrgAdmin], after.Roles);
    }

    [Fact]
    public async Task TwoAdminsDisablingEachOtherAtOnceLeaveOneActive()
    {
        // specs/users.md: the check and the change run under the organisation's row lock, so the second disable sees
        // the first and is refused; without the lock both could pass and leave no active Org Admin.
        var second = await AuthTestData.AddNamedAppUserAsync(_factory, _data.TenantA, "Second Admin", SystemRoles.OrgAdmin);
        var firstToken = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        var secondToken = await AuthTestData.SignInAsync(_client, second);
        var firstRead = await GetAsync(firstToken, _data.OrgAdminA.Id);
        var secondRead = await GetAsync(firstToken, second.Id);

        // Both requests are made to overlap for certain: the organisation's row is held from another connection until
        // both are seen waiting for it, then released. Without the lock in the writes, neither would wait, the check
        // below would time out, and the two could both pass.
        await using var holder = new NpgsqlConnection(postgres.ConnectionString);
        await holder.OpenAsync();
        await using var hold = await holder.BeginTransactionAsync();
        await using (var lockTenant = new NpgsqlCommand("SELECT 1 FROM tenant WHERE id = @id FOR UPDATE", holder, hold))
        {
            lockTenant.Parameters.AddWithValue("id", _data.TenantA);
            await lockTenant.ExecuteNonQueryAsync();
        }

        var requests = new[]
        {
            SendAsync(HttpMethod.Post, $"{_path}/{second.Id}/disable", firstToken, new { rowVersion = secondRead.RowVersion }),
            SendAsync(HttpMethod.Post, $"{_path}/{_data.OrgAdminA.Id}/disable", secondToken, new { rowVersion = firstRead.RowVersion }),
        };
        await WaitForLockWaitersAsync(2);
        await hold.CommitAsync();
        var answers = await Task.WhenAll(requests);

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], answers.Select(a => a.StatusCode).Order());
        foreach (var answer in answers)
        {
            answer.Dispose();
        }

        var statuses = new[] { (await GetAsync(firstToken, _data.OrgAdminA.Id)).Status, (await GetAsync(firstToken, second.Id)).Status };
        Assert.Equal(["active", "disabled"], statuses.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task DisablingEndsTheUsersSessionsAndStopsSignInUntilEnabled()
    {
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        var session = await RefreshCookie.SignInAsync(_client, _data.OrgUserA);
        var read = await GetAsync(token, _data.OrgUserA.Id);

        using var disable = await SendAsync(HttpMethod.Post, $"{_path}/{read.Id}/disable", token, new { rowVersion = read.RowVersion });

        Assert.Equal(HttpStatusCode.OK, disable.StatusCode);
        var disabled = (await disable.Content.ReadFromJsonAsync<UserResponse>())!;
        Assert.Equal("disabled", disabled.Status);
        Assert.NotNull(disabled.DisabledAt);
        Assert.True(await AllTokensRevokedAsync(read.Id));
        using (var refresh = await RefreshCookie.RefreshAsync(_client, session.RefreshToken))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
        }

        using (var signIn = await _client.PostAsJsonAsync(new Uri("/api/auth/login", UriKind.Relative), new { email = _data.OrgUserA.Email, password = AuthTestData.Password }))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, signIn.StatusCode);
        }

        using var enable = await SendAsync(HttpMethod.Post, $"{_path}/{read.Id}/enable", token, new { rowVersion = disabled.RowVersion });
        var enabled = (await enable.Content.ReadFromJsonAsync<UserResponse>())!;
        Assert.Equal(("active", (DateTimeOffset?)null), (enabled.Status, enabled.DisabledAt));
        Assert.NotEmpty(await AuthTestData.SignInAsync(_client, _data.OrgUserA));
    }

    [Fact]
    public async Task AResetGivesANewTemporaryPasswordAndEndsTheSessions()
    {
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        await RefreshCookie.SignInAsync(_client, _data.OrgUserA);
        var read = await GetAsync(token, _data.OrgUserA.Id);

        using var response = await SendAsync(HttpMethod.Post, $"{_path}/{read.Id}/reset-password", token, new { rowVersion = read.RowVersion });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var reset = (await response.Content.ReadFromJsonAsync<UserWithPasswordResponse>())!;
        Assert.True(reset.User.MustChangePassword);
        Assert.NotNull(reset.User.LastSignedInAt);
        Assert.True(await AllTokensRevokedAsync(read.Id));
        using (var old = await _client.PostAsJsonAsync(new Uri("/api/auth/login", UriKind.Relative), new { email = _data.OrgUserA.Email, password = AuthTestData.Password }))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, old.StatusCode);
        }

        Assert.NotEmpty(await SignInWithAsync(_data.OrgUserA.Email, reset.TemporaryPassword));
    }

    [Theory]
    [InlineData("put")]
    [InlineData("disable")]
    [InlineData("enable")]
    [InlineData("reset-password")]
    public async Task ASharedAccountIsRefusedOnEveryWrite(string write)
    {
        // FR-A4: only the Super Admin may change a shared account.
        var shared = await AuthTestData.AddDemoAppUserAsync(_factory, _data.TenantA);
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        var read = await GetAsync(token, shared.Id);

        using var response = write == "put"
            ? await SendAsync(HttpMethod.Put, $"{_path}/{shared.Id}", token, new { displayName = "Changed", rowVersion = read.RowVersion })
            : await SendAsync(HttpMethod.Post, $"{_path}/{shared.Id}/{write}", token, new { rowVersion = read.RowVersion });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(read.RowVersion, (await GetAsync(token, shared.Id)).RowVersion);
    }

    [Theory]
    [InlineData("put")]
    [InlineData("disable")]
    [InlineData("enable")]
    [InlineData("reset-password")]
    public async Task AnotherOrganisationsUserIsNotFoundAndUnchanged(string write)
    {
        // SPEC 7.1 rule 7: B's user through A's admin is 404, as a made-up ID, and nothing of it changes.
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        var bToken = await AuthTestData.SignInAsync(_client, _data.OrgAdminB);

        // A user of B that each write would change: a disabled one for enable, an active one otherwise.
        var target = await AuthTestData.AddNamedAppUserAsync(_factory, _data.TenantB, "B Target", SystemRoles.OrgUser);
        if (write == "enable")
        {
            await SetStatusInDatabaseAsync(target.Id, "Disabled");
        }

        var read = await GetAsync(bToken, target.Id);

        using var response = write == "put"
            ? await SendAsync(HttpMethod.Put, $"{_path}/{read.Id}", token, new { displayName = "Taken over", roles = new[] { SystemRoles.OrgUser }, rowVersion = read.RowVersion })
            : await SendAsync(HttpMethod.Post, $"{_path}/{read.Id}/{write}", token, new { rowVersion = read.RowVersion });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var after = await GetAsync(bToken, read.Id);
        Assert.Equal((read.RowVersion, read.DisplayName, read.Status), (after.RowVersion, after.DisplayName, after.Status));
    }

    [Theory]
    [InlineData("OrgUser", HttpStatusCode.Forbidden)]
    [InlineData("SuperAdmin", HttpStatusCode.Forbidden)]
    [InlineData("NoToken", HttpStatusCode.Unauthorized)]
    public async Task OnlyTheOrgAdminMayWriteUsers(string who, HttpStatusCode expected)
    {
        var token = who switch
        {
            "OrgUser" => await AuthTestData.SignInAsync(_client, _data.OrgUserA),
            "SuperAdmin" => await AuthTestData.SignInAsync(_client, _data.SuperAdmin),
            _ => null,
        };

        using var create = await SendAsync(HttpMethod.Post, _path, token, NewUser($"z-{Guid.NewGuid():N}@example.com", SystemRoles.OrgUser));
        using var disable = await SendAsync(HttpMethod.Post, $"{_path}/{_data.OrgUserA.Id}/disable", token, new { rowVersion = 1u });
        using var enable = await SendAsync(HttpMethod.Post, $"{_path}/{_data.DisabledA.Id}/enable", token, new { rowVersion = 1u });
        using var reset = await SendAsync(HttpMethod.Post, $"{_path}/{_data.OrgUserA.Id}/reset-password", token, new { rowVersion = 1u });

        Assert.All([create, disable, enable, reset], r => Assert.Equal(expected, r.StatusCode));
    }

    [Fact]
    public async Task TheListSearchesFiltersAndSorts()
    {
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        await AuthTestData.SignInAsync(_client, _data.OrgUserA); // A later sign-in than OrgAdminA's.

        var byName = await ListAsync(token, $"?search={Uri.EscapeDataString(_data.OrgUserA.Email[..10].ToUpperInvariant())}");
        var disabled = await ListAsync(token, "?status=disabled");
        var admins = await ListAsync(token, $"?role={SystemRoles.OrgAdmin}");
        var emailDescending = await ListAsync(token, "?sort=-email");
        var latestFirst = await ListAsync(token, "?sort=-lastSignedInAt");

        Assert.Equal(_data.OrgUserA.Id, Assert.Single(byName.Items).Id);
        Assert.Equal(_data.DisabledA.Id, Assert.Single(disabled.Items).Id);
        Assert.Equal(_data.OrgAdminA.Id, Assert.Single(admins.Items).Id);
        Assert.Equal(emailDescending.Items.Select(u => u.Email).OrderDescending(StringComparer.Ordinal), emailDescending.Items.Select(u => u.Email));
        Assert.Equal([_data.OrgUserA.Id, _data.OrgAdminA.Id, _data.DisabledA.Id], latestFirst.Items.Select(u => u.Id));
        Assert.Null(latestFirst.Items[2].LastSignedInAt); // Never signed in comes last when newest first.

        using var badSort = await SendAsync(HttpMethod.Get, $"{_path}?sort=password", token);
        Assert.Equal(HttpStatusCode.BadRequest, badSort.StatusCode);
    }

    private static object NewUser(string email, string role) =>
        new { email, displayName = " New Person ", phone = "021 555 0100", jobTitle = "Driver", roles = new[] { role } };

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string? token, object? body = null)
    {
        using var request = new HttpRequestMessage(method, new Uri(path, UriKind.Relative));
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        if (body is not null)
        {
            request.Content = JsonContent.Create(body, body.GetType());
        }

        return await _client.SendAsync(request);
    }

    private async Task<UserResponse> GetAsync(string token, Guid id)
    {
        using var response = await SendAsync(HttpMethod.Get, $"{_path}/{id}", token);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<UserResponse>())!;
    }

    private async Task<PagedResponse<UserResponse>> ListAsync(string token, string query)
    {
        using var response = await SendAsync(HttpMethod.Get, _path + query, token);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<PagedResponse<UserResponse>>())!;
    }

    private async Task<string> SignInWithAsync(string email, string password)
    {
        using var response = await _client.PostAsJsonAsync(new Uri("/api/auth/login", UriKind.Relative), new { email, password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString()!;
    }

    private static async Task<List<string>> ErrorKeysAsync(HttpResponseMessage response)
    {
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        return [.. problem.GetProperty("errors").EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal)];
    }

    private static async Task<string> ProblemTextAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors").GetProperty("email")[0].GetString()!;

    private async Task<bool> AllTokensRevokedAsync(Guid userId)
    {
        await using var connection = new NpgsqlConnection(postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT count(*) = count(revoked_at) AND count(*) > 0 FROM refresh_token WHERE app_user_id = @user", connection);
        command.Parameters.AddWithValue("user", userId);
        return (bool)(await command.ExecuteScalarAsync())!;
    }

    // Waits until `count` sessions of this database wait for a lock, for at most ten seconds. Only the first request
    // waits for the holder itself; the second queues behind the first for the same row.
    private async Task WaitForLockWaitersAsync(int count)
    {
        await using var connection = new NpgsqlConnection(postgres.ConnectionString);
        await connection.OpenAsync();
        for (var attempt = 0; attempt < 200; attempt++)
        {
            await using var command = new NpgsqlCommand(
                "SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'", connection);
            if ((long)(await command.ExecuteScalarAsync())! >= count)
            {
                return;
            }

            await Task.Delay(50);
        }

        Assert.Fail($"{count} requests never waited for the organisation's lock.");
    }

    private async Task SetStatusInDatabaseAsync(Guid userId, string status) =>
        await ExecuteAsync("UPDATE app_user SET status = @status WHERE id = @id", ("status", status), ("id", userId));

    private async Task ExecuteAsync(string sql, params (string Name, object Value)[] parameters)
    {
        await using var connection = new NpgsqlConnection(postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        await command.ExecuteNonQueryAsync();
    }
}
