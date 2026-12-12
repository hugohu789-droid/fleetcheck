using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FleetCheck.Application.Authorization;
using FleetCheck.Application.Common;
using FleetCheck.Application.Users;
using FleetCheck.Integration.Tests.Auth;
using FleetCheck.Integration.Tests.Logs;
using Npgsql;

namespace FleetCheck.Integration.Tests.Organisations;

/// <summary>
/// specs/users.md, an organisation's users (task 3; SPEC 7.1 rule 1, exception): the Super Admin lists one
/// organisation's users, adds an Org Admin, disables, enables and resets; a user of another organisation addressed under
/// this one is 404 and unchanged, and no organisation user reaches the endpoints. In organisation A, OrgAdminA is the
/// only Org Admin.
/// </summary>
public sealed class OrganisationUserTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
{
    private ApiFactory _factory = null!; // Set in InitializeAsync, which xUnit runs before each test.
    private HttpClient _client = null!; // As above.
    private AuthTestData _data = null!; // As above.
    private string _token = null!; // The Super Admin's. As above.

    public async Task InitializeAsync()
    {
        _factory = new ApiFactory(postgres.ConnectionString);
        _client = _factory.CreateClient(RefreshCookie.NoCookieJar);
        _data = await AuthTestData.CreateAsync(_factory, postgres.ConnectionString);
        _token = await AuthTestData.SignInAsync(_client, _data.SuperAdmin);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task TheListHasTheOrganisationsUsersAndNoOthers()
    {
        using var all = await SendAsync(HttpMethod.Get, Path(_data.TenantA), _token);
        using var admins = await SendAsync(HttpMethod.Get, $"{Path(_data.TenantA)}?role={await AuthTestData.RoleIdAsync(_factory, _data.TenantA, SystemRoles.OrgAdmin)}", _token);
        using var badSort = await SendAsync(HttpMethod.Get, $"{Path(_data.TenantA)}?sort=password", _token);

        var page = (await all.Content.ReadFromJsonAsync<PagedResponse<UserResponse>>())!;
        Assert.Equal(
            new[] { _data.OrgAdminA.Id, _data.OrgUserA.Id, _data.DisabledA.Id }.Order(),
            page.Items.Select(u => u.Id).Order());
        Assert.Equal(3, page.Total);
        Assert.Equal(_data.OrgAdminA.Id, Assert.Single((await admins.Content.ReadFromJsonAsync<PagedResponse<UserResponse>>())!.Items).Id);
        Assert.Equal(HttpStatusCode.BadRequest, badSort.StatusCode);
    }

    [Fact]
    public async Task AnAddedOrgAdminSignsInChangesThePasswordAndManagesTheOrganisation()
    {
        var email = $"admin-{Guid.NewGuid():N}@example.com";

        // A role in the body is not a field of the request: the new user is an Org Admin whatever it says.
        using var response = await SendAsync(HttpMethod.Post, Path(_data.TenantA), _token,
            new { email = $" {email.ToUpperInvariant()} ", displayName = " New Admin ", phone = " ", jobTitle = "Manager", roles = new[] { SystemRoles.SuperAdmin } });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<UserWithPasswordResponse>())!;
        Assert.Equal((email, "New Admin", null, "Manager"), (created.User.Email, created.User.DisplayName, created.User.Phone, created.User.JobTitle));
        Assert.Equal([SystemRoles.OrgAdmin], created.User.Roles.Select(r => r.Code));
        Assert.True(created.User.MustChangePassword);
        Assert.Equal($"{Path(_data.TenantA)}/{created.User.Id}", response.Headers.Location!.AbsolutePath);

        var adminToken = await SignInWithAsync(email, created.TemporaryPassword);
        using (var held = await SendAsync(HttpMethod.Get, "/api/users", adminToken))
        {
            Assert.Equal(HttpStatusCode.Forbidden, held.StatusCode);
        }

        using (var change = await SendAsync(HttpMethod.Post, "/api/auth/change-password", adminToken, new { currentPassword = created.TemporaryPassword, newPassword = "My-own-password-7" }))
        {
            Assert.Equal(HttpStatusCode.NoContent, change.StatusCode);
        }

        using var users = await SendAsync(HttpMethod.Get, "/api/users", adminToken);
        var page = (await users.Content.ReadFromJsonAsync<PagedResponse<UserResponse>>())!;
        Assert.Contains(page.Items, u => u.Id == _data.OrgUserA.Id);
        Assert.DoesNotContain(page.Items, u => u.Id == _data.OrgAdminB.Id);

        // Written in organisation A's audit log, by the Super Admin.
        var row = Assert.Single(await AuditRows.OfEntityAsync(postgres.ConnectionString, created.User.Id), r => r.EntityType == "app_user" && r.ActedBy == _data.SuperAdmin.Id);
        Assert.Equal(("audit_log", _data.TenantA, "PlatformUser"), (row.Table, row.TenantId, row.ActedByKind));
    }

    [Fact]
    public async Task AnInvalidOrUsedEmailAndAMissingNameAreRefusedByField()
    {
        using var used = await SendAsync(HttpMethod.Post, Path(_data.TenantA), _token, new { email = _data.OrgAdminB.Email, displayName = "X" });
        using var platform = await SendAsync(HttpMethod.Post, Path(_data.TenantA), _token, new { email = _data.SuperAdmin.Email, displayName = "X" });
        using var invalid = await SendAsync(HttpMethod.Post, Path(_data.TenantA), _token, new { email = "not-an-email", displayName = " " });

        Assert.Equal(["email"], await ErrorKeysAsync(used));
        Assert.Equal(["email"], await ErrorKeysAsync(platform));
        Assert.Equal(["displayName", "email"], await ErrorKeysAsync(invalid));
    }

    [Fact]
    public async Task DisablingEndsTheSessionsAndEnablingLetsTheUserSignInAgain()
    {
        var session = await RefreshCookie.SignInAsync(_client, _data.OrgUserA);
        var read = await GetAsync(_data.TenantA, _data.OrgUserA.Id);

        using var disable = await WriteAsync(_data.TenantA, read.Id, "disable", read.RowVersion);

        var disabled = (await disable.Content.ReadFromJsonAsync<UserResponse>())!;
        Assert.Equal("disabled", disabled.Status);
        Assert.Equal(_data.SuperAdmin.Id, await DisabledByAsync(read.Id));
        using (var refresh = await RefreshCookie.RefreshAsync(_client, session.RefreshToken))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
        }

        Assert.Equal(HttpStatusCode.Unauthorized, await SignInStatusAsync(_data.OrgUserA.Email, AuthTestData.Password));

        using var stale = await WriteAsync(_data.TenantA, read.Id, "enable", read.RowVersion);
        using var enable = await WriteAsync(_data.TenantA, read.Id, "enable", disabled.RowVersion);
        Assert.Equal((HttpStatusCode.Conflict, HttpStatusCode.OK), (stale.StatusCode, enable.StatusCode));
        Assert.Equal(HttpStatusCode.OK, await SignInStatusAsync(_data.OrgUserA.Email, AuthTestData.Password));
    }

    [Fact]
    public async Task TheOnlyOrgAdminsPasswordCanBeResetButTheyCannotBeDisabled()
    {
        var session = await RefreshCookie.SignInAsync(_client, _data.OrgAdminA);
        var read = await GetAsync(_data.TenantA, _data.OrgAdminA.Id);

        using var disable = await WriteAsync(_data.TenantA, read.Id, "disable", read.RowVersion);
        using var reset = await WriteAsync(_data.TenantA, read.Id, "reset-password", read.RowVersion);

        Assert.Equal(HttpStatusCode.Conflict, disable.StatusCode);
        Assert.Equal("urn:fleetcheck:problem:last-org-admin", (await disable.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("type").GetString());
        var answer = (await reset.Content.ReadFromJsonAsync<UserWithPasswordResponse>())!;
        Assert.True(answer.User.MustChangePassword);
        using (var refresh = await RefreshCookie.RefreshAsync(_client, session.RefreshToken))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
        }

        Assert.Equal(HttpStatusCode.Unauthorized, await SignInStatusAsync(_data.OrgAdminA.Email, AuthTestData.Password));
        Assert.Equal(HttpStatusCode.OK, await SignInStatusAsync(_data.OrgAdminA.Email, answer.TemporaryPassword));
    }

    [Fact]
    public async Task ASharedAccountIsListedAndRefusedOnEveryWrite()
    {
        var shared = await AuthTestData.AddDemoAppUserAsync(_factory, _data.TenantA);
        var read = await GetAsync(_data.TenantA, shared.Id);

        Assert.True(read.IsShared);
        foreach (var write in new[] { "disable", "enable", "reset-password" })
        {
            using var response = await WriteAsync(_data.TenantA, shared.Id, write, read.RowVersion);
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        Assert.Equal(read.RowVersion, (await GetAsync(_data.TenantA, shared.Id)).RowVersion);
    }

    [Fact]
    public async Task ASuspendedOrganisationsUsersCanBeManagedButNotSignIn()
    {
        await SetAsync("UPDATE tenant SET status = 'Suspended' WHERE id = @id", _data.TenantA);
        var read = await GetAsync(_data.TenantA, _data.OrgUserA.Id);

        using var reset = await WriteAsync(_data.TenantA, read.Id, "reset-password", read.RowVersion);

        Assert.Equal(HttpStatusCode.OK, reset.StatusCode);
        var password = (await reset.Content.ReadFromJsonAsync<UserWithPasswordResponse>())!.TemporaryPassword;
        Assert.Equal(HttpStatusCode.Forbidden, await SignInStatusAsync(_data.OrgUserA.Email, password));
    }

    [Theory]
    [InlineData("get")]
    [InlineData("disable")]
    [InlineData("enable")]
    [InlineData("reset-password")]
    public async Task AUserOfAnotherOrganisationIsNotFoundUnderThisOneAndUnchanged(string call)
    {
        // B's user with their real ID and row version, addressed under A; one that the write would change.
        var target = await AuthTestData.AddNamedAppUserAsync(_factory, _data.TenantB, "B Target", SystemRoles.OrgUser);
        if (call == "enable")
        {
            await SetAsync("UPDATE app_user SET status = 'Disabled' WHERE id = @id", target.Id);
        }

        var read = await GetAsync(_data.TenantB, target.Id);
        var audited = (await AuditRows.OfEntityAsync(postgres.ConnectionString, target.Id)).Count;

        using var response = call == "get"
            ? await SendAsync(HttpMethod.Get, $"{Path(_data.TenantA)}/{target.Id}", _token)
            : await WriteAsync(_data.TenantA, target.Id, call, read.RowVersion);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var after = await GetAsync(_data.TenantB, target.Id);
        Assert.Equal((read.RowVersion, read.Status, read.MustChangePassword), (after.RowVersion, after.Status, after.MustChangePassword));
        Assert.Equal(audited, (await AuditRows.OfEntityAsync(postgres.ConnectionString, target.Id)).Count);
    }

    [Fact]
    public async Task AnOrganisationThatDoesNotExistIsNotFoundOnEveryEndpoint()
    {
        var statuses = await EveryEndpointAsync(Guid.CreateVersion7(), _token);

        Assert.All(statuses, status => Assert.Equal(HttpStatusCode.NotFound, status));
    }

    [Theory]
    [InlineData("OrgAdmin", HttpStatusCode.Forbidden)]
    [InlineData("OrgUser", HttpStatusCode.Forbidden)]
    [InlineData("NoToken", HttpStatusCode.Unauthorized)]
    public async Task OnlyTheSuperAdminReachesTheEndpointsEvenForTheCallersOwnOrganisation(string who, HttpStatusCode expected)
    {
        var token = who switch
        {
            "OrgAdmin" => await AuthTestData.SignInAsync(_client, _data.OrgAdminA),
            "OrgUser" => await AuthTestData.SignInAsync(_client, _data.OrgUserA),
            _ => null,
        };

        var own = await EveryEndpointAsync(_data.TenantA, token);
        var other = await EveryEndpointAsync(_data.TenantB, token);

        Assert.All([.. own, .. other], status => Assert.Equal(expected, status));
    }

    private async Task<List<HttpStatusCode>> EveryEndpointAsync(Guid organisation, string? token)
    {
        var path = Path(organisation);
        var user = $"{path}/{_data.OrgUserA.Id}";
        var body = new { rowVersion = 1u };
        var statuses = new List<HttpStatusCode>();
        foreach (var (method, url, content) in new (HttpMethod, string, object?)[]
        {
            (HttpMethod.Get, path, null),
            (HttpMethod.Get, user, null),
            (HttpMethod.Post, path, new { email = $"x-{Guid.NewGuid():N}@example.com", displayName = "X" }),
            (HttpMethod.Post, $"{user}/disable", body),
            (HttpMethod.Post, $"{user}/enable", body),
            (HttpMethod.Post, $"{user}/reset-password", body),
        })
        {
            using var response = await SendAsync(method, url, token, content);
            statuses.Add(response.StatusCode);
        }

        return statuses;
    }

    private static string Path(Guid organisation) => $"/api/platform/organisations/{organisation}/users";

    private Task<HttpResponseMessage> WriteAsync(Guid organisation, Guid id, string action, uint rowVersion) =>
        SendAsync(HttpMethod.Post, $"{Path(organisation)}/{id}/{action}", _token, new { rowVersion });

    private async Task<UserResponse> GetAsync(Guid organisation, Guid id)
    {
        using var response = await SendAsync(HttpMethod.Get, $"{Path(organisation)}/{id}", _token);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<UserResponse>())!;
    }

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

    private async Task<string> SignInWithAsync(string email, string password)
    {
        using var response = await _client.PostAsJsonAsync(new Uri("/api/auth/login", UriKind.Relative), new { email, password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString()!;
    }

    private async Task<HttpStatusCode> SignInStatusAsync(string email, string password)
    {
        using var response = await _client.PostAsJsonAsync(new Uri("/api/auth/login", UriKind.Relative), new { email, password });
        return response.StatusCode;
    }

    private static async Task<List<string>> ErrorKeysAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        return [.. problem.GetProperty("errors").EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal)];
    }

    private async Task<Guid?> DisabledByAsync(Guid userId)
    {
        await using var connection = new NpgsqlConnection(postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT disabled_by FROM app_user WHERE id = @id", connection);
        command.Parameters.AddWithValue("id", userId);
        return await command.ExecuteScalarAsync() as Guid?;
    }

    private async Task SetAsync(string sql, Guid id)
    {
        await using var connection = new NpgsqlConnection(postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("id", id);
        Assert.Equal(1, await command.ExecuteNonQueryAsync());
    }
}
