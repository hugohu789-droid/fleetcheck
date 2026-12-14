using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using FleetCheck.Application.Authorization;
using FleetCheck.Application.Common;
using FleetCheck.Application.Organisations;
using FleetCheck.Domain.Users;
using FleetCheck.Infrastructure.Persistence;
using FleetCheck.Integration.Tests.Auth;
using FleetCheck.Integration.Tests.Logs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace FleetCheck.Integration.Tests.Organisations;

/// <summary>
/// FR-T1 and FR-T5 (specs/organisations-and-subscriptions.md, Organisations): the Super Admin lists, reads, creates,
/// edits and suspends organisations; suspending ends the users' sessions and stops sign-in (specs/auth.md, FR-A1,
/// FR-A2). Only the Super Admin reaches these endpoints. Each test has its own organisations (<see cref="AuthTestData"/>).
/// </summary>
public sealed class OrganisationTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
{
    private const string _path = "/api/platform/organisations";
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
    public async Task TheSuperAdminListsOrganisationsWithTheirCodeStatusAndActiveUsers()
    {
        var token = await AuthTestData.SignInAsync(_client, _data.SuperAdmin);

        using var response = await SendAsync(HttpMethod.Get, $"{_path}?search={Uri.EscapeDataString(_data.OrganisationAName)}", token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = (await response.Content.ReadFromJsonAsync<PagedResponse<OrganisationSummaryResponse>>())!;
        var row = Assert.Single(page.Items);
        Assert.Equal((_data.TenantA, _data.OrganisationAName, "active"), (row.Id, row.TradingName, row.Status));
        Assert.Matches("^FC-\\d{4,}$", row.Code);

        // The Org Admin and the Org User; the disabled user is not counted.
        Assert.Equal(2, row.ActiveUserCount);
        Assert.Null(row.UserLimit);
        Assert.Null(row.SubscriptionEndDate);
    }

    [Fact]
    public async Task TheListFiltersByStatusAndFindsByCode()
    {
        var token = await AuthTestData.SignInAsync(_client, _data.SuperAdmin);
        var b = await GetAsync(token, _data.TenantB);
        await ChangeStatusAsync(token, _data.TenantB, "suspended", b.RowVersion);

        var suspended = await ListAsync(token, "?status=suspended&pageSize=100");
        var byCode = await ListAsync(token, $"?search={b.Code}");

        Assert.Contains(suspended.Items, o => o.Id == _data.TenantB);
        Assert.DoesNotContain(suspended.Items, o => o.Id == _data.TenantA);
        Assert.Equal(_data.TenantB, Assert.Single(byCode.Items).Id);
    }

    [Fact]
    public async Task TheSuperAdminCreatesAnOrganisationInTrialWithItsFirstOrgAdmin()
    {
        var token = await AuthTestData.SignInAsync(_client, _data.SuperAdmin);
        var email = $"first-admin-{Guid.NewGuid():N}@example.com";

        using var response = await SendAsync(HttpMethod.Post, _path, token, NewOrganisation(email));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<CreatedOrganisationResponse>())!;
        Assert.Equal(("trial", "Southern Haulage", "Southern Haulage Limited"), (created.Organisation.Status, created.Organisation.TradingName, created.Organisation.LegalName));
        Assert.Matches("^FC-\\d{4,}$", created.Organisation.Code);
        Assert.Null(created.Organisation.PostalAddress);
        Assert.Equal(("1 Main Road", "NZ"), (created.Organisation.PhysicalAddress!.Line1, created.Organisation.PhysicalAddress.Country));
        Assert.Equal((email, "First Admin"), (created.FirstAdmin.Email, created.FirstAdmin.DisplayName));
        Assert.Equal(16, created.FirstAdmin.TemporaryPassword.Length);
        Assert.Equal(response.Headers.Location!.AbsolutePath, $"{_path}/{created.Organisation.Id}");

        // The first admin is an Org Admin of the new organisation, must change the password, and signs in with it.
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
            using (TenantScope.For(created.Organisation.Id))
            {
                var user = await db.Set<AppUser>().SingleAsync(u => u.Id == created.FirstAdmin.Id);
                Assert.True(user.MustChangePassword);
            }
        }

        // The first admin signs in with the temporary password; the next test shows what it may do with it.
        var accessToken = await SignInWithAsync(email, created.FirstAdmin.TemporaryPassword);
        using var me = await AuthTestData.GetMeAsync(_client, accessToken);
        var signedIn = await me.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal([SystemRoles.OrgAdmin], signedIn.GetProperty("roles").EnumerateArray().Select(r => r.GetProperty("code").GetString()));
        Assert.True(signedIn.GetProperty("mustChangePassword").GetBoolean());
    }

    [Fact]
    public async Task TheFirstAdminCanOnlyChangeTheTemporaryPasswordUntilItIsChanged()
    {
        // FR-A1, must change password: every endpoint but me, change password, refresh and logout is 403 with its own
        // type until the password is changed; the mark is read from the database, so the same token works after.
        var superToken = await AuthTestData.SignInAsync(_client, _data.SuperAdmin);
        var email = $"first-admin-{Guid.NewGuid():N}@example.com";
        var created = await CreateAsync(superToken, email);
        var token = await SignInWithAsync(email, created.FirstAdmin.TemporaryPassword);

        using (var users = await SendAsync(HttpMethod.Get, "/api/users", token))
        using (var vehicles = await SendAsync(HttpMethod.Get, "/api/vehicles", token))
        using (var badBody = await SendAsync(HttpMethod.Post, "/api/vehicles", token, new { }))
        {
            // The malformed create is refused before validation: 403, not 400.
            foreach (var refused in new[] { users, vehicles, badBody })
            {
                Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
                var problem = await refused.Content.ReadFromJsonAsync<JsonElement>();
                Assert.Equal("urn:fleetcheck:problem:password-change-required", problem.GetProperty("type").GetString());
            }
        }

        // Sign-out is allowed (a second session, so this one stays).
        var second = await RefreshCookie.SessionFromAsync(await _client.PostAsJsonAsync(new Uri("/api/auth/login", UriKind.Relative), new { email, password = created.FirstAdmin.TemporaryPassword }));
        using (var logout = await RefreshCookie.LogoutAsync(_client, second.AccessToken, second.RefreshToken))
        {
            Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        }

        using (var change = await SendAsync(HttpMethod.Post, "/api/auth/change-password", token, new { currentPassword = created.FirstAdmin.TemporaryPassword, newPassword = "My-own-password-7" }))
        {
            Assert.Equal(HttpStatusCode.NoContent, change.StatusCode);
        }

        using var after = await SendAsync(HttpMethod.Get, "/api/users", token);
        Assert.Equal(HttpStatusCode.OK, after.StatusCode);
        using var me = await AuthTestData.GetMeAsync(_client, token);
        Assert.False((await me.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("mustChangePassword").GetBoolean());
    }

    [Fact]
    public async Task AnAccountWithoutTheMarkIsNotHeldBack()
    {
        // The demo and seeded accounts have no mark: their requests reach the endpoint as before.
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);

        using var users = await SendAsync(HttpMethod.Get, "/api/users", token);
        using var me = await AuthTestData.GetMeAsync(_client, token);

        Assert.Equal(HttpStatusCode.OK, users.StatusCode);
        Assert.False((await me.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("mustChangePassword").GetBoolean());
    }

    [Fact]
    public async Task TwoOrganisationsCreatedGetDifferentCodes()
    {
        var token = await AuthTestData.SignInAsync(_client, _data.SuperAdmin);

        var first = await CreateAsync(token, $"one-{Guid.NewGuid():N}@example.com");
        var second = await CreateAsync(token, $"two-{Guid.NewGuid():N}@example.com");

        Assert.NotEqual(first.Organisation.Code, second.Organisation.Code);
    }

    [Theory]
    [InlineData("org")] // An Org Admin of another organisation has it.
    [InlineData("platform")] // A platform user has it (emails are unique across both tables, SPEC 3.2).
    public async Task AnEmailAlreadyUsedIsRefusedOnTheFirstAdminAndNothingIsCreated(string usedBy)
    {
        var token = await AuthTestData.SignInAsync(_client, _data.SuperAdmin);
        var email = usedBy == "org" ? _data.OrgAdminB.Email : _data.OtherSuperAdmin.Email;
        var before = await CountTenantsAsync();

        using var response = await SendAsync(HttpMethod.Post, _path, token, NewOrganisation(email.ToUpperInvariant()));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(["firstAdmin.email"], await ErrorKeysAsync(response));
        Assert.Equal(before, await CountTenantsAsync());
    }

    [Fact]
    public async Task EachMissingOrInvalidFieldIsRefusedByItsPath()
    {
        var token = await AuthTestData.SignInAsync(_client, _data.SuperAdmin);
        var body = NewOrganisation($"x-{Guid.NewGuid():N}@example.com");
        body["tradingName"] = "   ";
        body["nzbn"] = "123";
        body["timeZone"] = "Europe/London";
        body["primaryContact"]!["email"] = "not-an-email";
        body["physicalAddress"]!["line1"] = null;
        body["physicalAddress"]!["country"] = "AU"; // Not the jurisdiction's country (NZ).
        body["postalAddress"] = new JsonObject { ["line1"] = "PO Box 1", ["city"] = "Auckland", ["postcode"] = "12345678901", ["country"] = "AU" };
        body["firstAdmin"]!["displayName"] = "";

        using var response = await SendAsync(HttpMethod.Post, _path, token, body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            ["firstAdmin.displayName", "nzbn", "physicalAddress.country", "physicalAddress.line1", "postalAddress.postcode", "primaryContact.email", "timeZone", "tradingName"],
            await ErrorKeysAsync(response));
    }

    [Fact]
    public async Task TheSuperAdminEditsAnOrganisationWithTheVersionTheyReadAndAStaleOneIsAConflict()
    {
        var token = await AuthTestData.SignInAsync(_client, _data.SuperAdmin);
        var read = await GetAsync(token, _data.TenantA);
        var body = Fields("  Renamed Freight  ");
        body["rowVersion"] = read.RowVersion;

        using var response = await SendAsync(HttpMethod.Put, $"{_path}/{_data.TenantA}", token, body);
        using var stale = await SendAsync(HttpMethod.Put, $"{_path}/{_data.TenantA}", token, body);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var edited = (await response.Content.ReadFromJsonAsync<OrganisationResponse>())!;
        Assert.Equal(("Renamed Freight", read.Code, "active"), (edited.TradingName, edited.Code, edited.Status));
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);

        // An organisation's own row goes to the platform audit log (FR-L1).
        var audit = await AuditRows.OfEntityAsync(postgres.ConnectionString, _data.TenantA);
        Assert.Contains(audit, r => r.Action == "Updated" && r.Table == "platform_audit_log" && r.ActedBy == _data.SuperAdmin.Id);
    }

    [Fact]
    public async Task AnEditOfOnlyTheContactOrAnAddressIsInTheAuditLog()
    {
        var token = await AuthTestData.SignInAsync(_client, _data.SuperAdmin);
        var body = Fields("Addressed Freight");
        body["postalAddress"] = null;
        await SaveAsync();

        body["physicalAddress"]!["line1"] = "2 New Road";
        Assert.Equal(["physical_line1 / 2 New Road"], await SaveAsync());

        body["primaryContact"]!["name"] = "New Contact";
        Assert.Equal(["primary_contact_name / New Contact"], await SaveAsync());

        // From none to one and back, each field of it.
        body["postalAddress"] = new JsonObject { ["line1"] = "PO Box 1", ["city"] = "Auckland", ["postcode"] = "1140", ["country"] = "NZ" };
        Assert.Equal(["postal_city / Auckland", "postal_country / NZ", "postal_line1 / PO Box 1", "postal_postcode / 1140"], await SaveAsync());
        body["postalAddress"] = null;
        Assert.Equal(["postal_city / ", "postal_country / ", "postal_line1 / ", "postal_postcode / "], await SaveAsync());

        // Saved again with nothing changed: no row.
        var rows = (await AuditRows.OfEntityAsync(postgres.ConnectionString, _data.TenantA)).Count;
        await SaveAsync();
        Assert.Equal(rows, (await AuditRows.OfEntityAsync(postgres.ConnectionString, _data.TenantA)).Count);

        // What the latest audit row says: each field and its new value.
        async Task<string[]> SaveAsync()
        {
            body["rowVersion"] = (await GetAsync(token, _data.TenantA)).RowVersion;
            using var response = await SendAsync(HttpMethod.Put, $"{_path}/{_data.TenantA}", token, body);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var row = (await AuditRows.OfEntityAsync(postgres.ConnectionString, _data.TenantA))[^1];
            return [.. row.Fields.Select(f => $"{f.Field} / {f.NewValue}").Order(StringComparer.Ordinal)];
        }
    }

    [Fact]
    public async Task AnUnknownOrganisationIsNotFound()
    {
        var token = await AuthTestData.SignInAsync(_client, _data.SuperAdmin);
        var body = Fields("Nobody");
        body["rowVersion"] = 1;

        using var get = await SendAsync(HttpMethod.Get, $"{_path}/{Guid.NewGuid()}", token);
        using var put = await SendAsync(HttpMethod.Put, $"{_path}/{Guid.NewGuid()}", token, body);

        Assert.Equal((HttpStatusCode.NotFound, HttpStatusCode.NotFound), (get.StatusCode, put.StatusCode));
    }

    [Theory]
    [InlineData("suspended")]
    [InlineData("cancelled")]
    public async Task SuspendingOrCancellingEndsTheUsersSessionsAndStopsSignInUntilActiveAgain(string closed)
    {
        var superToken = await AuthTestData.SignInAsync(_client, _data.SuperAdmin);
        var session = await RefreshCookie.SignInAsync(_client, _data.OrgAdminA);
        var otherSession = await RefreshCookie.SignInAsync(_client, _data.OrgAdminB);
        var read = await GetAsync(superToken, _data.TenantA);

        var suspended = await ChangeStatusAsync(superToken, _data.TenantA, closed, read.RowVersion, "Unpaid invoice");

        Assert.Equal(closed, suspended.Status);
        Assert.True(await AllRevokedAsync(_data.TenantA));
        using (var refresh = await RefreshCookie.RefreshAsync(_client, session.RefreshToken))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
        }

        using (var signIn = await _client.PostAsJsonAsync(new Uri("/api/auth/login", UriKind.Relative), new { email = _data.OrgAdminA.Email, password = AuthTestData.Password }))
        {
            Assert.Equal(HttpStatusCode.Forbidden, signIn.StatusCode);
            var problem = await signIn.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("urn:fleetcheck:problem:organisation-suspended", problem.GetProperty("type").GetString());
        }

        // The refused sign-in is in the security log with its reason (FR-L2).
        var logged = await SecurityLogRows.OfUserAsync(postgres.ConnectionString, _data.OrgAdminA.Id);
        Assert.Contains(logged, r => (r.Event, r.Reason) == ("SignInRefused", "OrganisationInactive"));

        // A wrong password is still the usual answer, so the status is not told to someone without the password.
        using (var wrong = await _client.PostAsJsonAsync(new Uri("/api/auth/login", UriKind.Relative), new { email = _data.OrgAdminA.Email, password = "wrong-password-1" }))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        }

        // Another organisation is not touched.
        using (var other = await RefreshCookie.RefreshAsync(_client, otherSession.RefreshToken))
        {
            Assert.Equal(HttpStatusCode.OK, other.StatusCode);
        }

        // The reason is recorded with the status change in the audit log.
        var audit = await AuditRows.OfEntityAsync(postgres.ConnectionString, _data.TenantA);
        Assert.Contains(audit.SelectMany(r => r.Fields), f => f.Field == "status_reason" && f.NewValue == "Unpaid invoice");

        await ChangeStatusAsync(superToken, _data.TenantA, "active", suspended.RowVersion);
        Assert.NotEmpty(await AuthTestData.SignInAsync(_client, _data.OrgAdminA));
    }

    [Theory]
    [InlineData("Suspended")]
    [InlineData("Cancelled")]
    public async Task ARefreshTokenStillLiveWhenTheOrganisationClosedIsRefusedAndRevoked(string closed)
    {
        // FR-A2: the refresh checks the organisation itself. A token issued after the status change read the tokens
        // to revoke (a login or refresh racing it) is still live; the status is set in the database here, so the
        // token is not revoked first and only the refresh-time check can refuse it.
        var session = await RefreshCookie.SignInAsync(_client, _data.OrgAdminA);
        await ExecuteAsync("UPDATE tenant SET status = @status WHERE id = @tenant", ("status", closed), ("tenant", _data.TenantA));

        using var refresh = await RefreshCookie.RefreshAsync(_client, session.RefreshToken);

        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
        Assert.True(await AllRevokedAsync(_data.TenantA));
    }

    [Fact]
    public async Task SettingTheStatusItAlreadyHasIsRefusedOnStatus()
    {
        var token = await AuthTestData.SignInAsync(_client, _data.SuperAdmin);
        var read = await GetAsync(token, _data.TenantA);

        using var response = await SendAsync(HttpMethod.Post, $"{_path}/{_data.TenantA}/status", token, new { status = "active", rowVersion = read.RowVersion });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(["status"], await ErrorKeysAsync(response));
    }

    [Fact]
    public async Task AnOrganisationUserCannotReachAnyOrganisationEndpoint()
    {
        // SPEC 7.1 rule 1's exception: only the platform permission reaches another organisation through the route.
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        Assert.DoesNotContain(Permissions.TenantManage, _data.OrgAdminA.Permissions);

        using var list = await SendAsync(HttpMethod.Get, _path, token);
        using var get = await SendAsync(HttpMethod.Get, $"{_path}/{_data.TenantB}", token);
        using var create = await SendAsync(HttpMethod.Post, _path, token, NewOrganisation($"y-{Guid.NewGuid():N}@example.com"));
        var b = await GetAsync(await AuthTestData.SignInAsync(_client, _data.SuperAdmin), _data.TenantB);
        var takeOver = Fields("Taken over");
        takeOver["rowVersion"] = b.RowVersion;
        using var put = await SendAsync(HttpMethod.Put, $"{_path}/{_data.TenantB}", token, takeOver);
        using var status = await SendAsync(HttpMethod.Post, $"{_path}/{_data.TenantB}/status", token, new { status = "suspended", rowVersion = b.RowVersion });
        using var anonymous = await SendAsync(HttpMethod.Get, _path, token: null);

        Assert.All([list, get, create, put, status], r => Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode));
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        var after = await GetAsync(await AuthTestData.SignInAsync(_client, _data.SuperAdmin), _data.TenantB);
        Assert.Equal(("active", b.TradingName), (after.Status, after.TradingName));
    }

    private static JsonObject Fields(string tradingName) => new()
    {
        ["tradingName"] = tradingName,
        ["legalName"] = $"{tradingName.Trim()} Limited",
        ["nzbn"] = "9429041234567",
        ["gstNumber"] = null,
        ["jurisdictionCode"] = "NZ",
        ["timeZone"] = "Pacific/Auckland",
        ["currency"] = "NZD",
        ["internalNotes"] = "Signed up at the expo.\nCall in March.",
        ["primaryContact"] = new JsonObject { ["name"] = "Pat Contact", ["email"] = "pat@example.com", ["phone"] = "021 555 0100" },
        ["billingEmail"] = "accounts@example.com",
        ["physicalAddress"] = new JsonObject { ["line1"] = "1 Main Road", ["line2"] = "", ["city"] = "Auckland", ["region"] = null, ["postcode"] = "1010", ["country"] = "NZ" },
        ["postalAddress"] = null,
    };

    private static JsonObject NewOrganisation(string firstAdminEmail)
    {
        var body = Fields("Southern Haulage");
        body["firstAdmin"] = new JsonObject { ["email"] = firstAdminEmail, ["displayName"] = " First Admin " };
        return body;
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

    private async Task<OrganisationResponse> GetAsync(string token, Guid id)
    {
        using var response = await SendAsync(HttpMethod.Get, $"{_path}/{id}", token);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<OrganisationResponse>())!;
    }

    private async Task<PagedResponse<OrganisationSummaryResponse>> ListAsync(string token, string query)
    {
        using var response = await SendAsync(HttpMethod.Get, _path + query, token);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<PagedResponse<OrganisationSummaryResponse>>())!;
    }

    private async Task<CreatedOrganisationResponse> CreateAsync(string token, string email)
    {
        using var response = await SendAsync(HttpMethod.Post, _path, token, NewOrganisation(email));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<CreatedOrganisationResponse>())!;
    }

    private async Task<OrganisationResponse> ChangeStatusAsync(string token, Guid id, string status, uint rowVersion, string? reason = null)
    {
        using var response = await SendAsync(HttpMethod.Post, $"{_path}/{id}/status", token, new { status, reason, rowVersion });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<OrganisationResponse>())!;
    }

    private static async Task<List<string>> ErrorKeysAsync(HttpResponseMessage response)
    {
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        return [.. problem.GetProperty("errors").EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal)];
    }

    private async Task<long> CountTenantsAsync()
    {
        await using var connection = new NpgsqlConnection(postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT count(*) FROM tenant", connection);
        return (long)(await command.ExecuteScalarAsync())!;
    }

    private async Task<string> SignInWithAsync(string email, string password)
    {
        using var response = await _client.PostAsJsonAsync(new Uri("/api/auth/login", UriKind.Relative), new { email, password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString()!;
    }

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

    private async Task<bool> AllRevokedAsync(Guid tenantId)
    {
        await using var connection = new NpgsqlConnection(postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT count(*) = count(revoked_at) AND count(*) > 0 FROM refresh_token WHERE tenant_id = @tenant", connection);
        command.Parameters.AddWithValue("tenant", tenantId);
        return (bool)(await command.ExecuteScalarAsync())!;
    }
}
