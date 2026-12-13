using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FleetCheck.Application.Auth;
using FleetCheck.Application.Authorization;
using FleetCheck.Application.Common;
using FleetCheck.Application.Roles;
using FleetCheck.Application.Users;
using FleetCheck.Integration.Tests.Auth;
using FleetCheck.Integration.Tests.Logs;

namespace FleetCheck.Integration.Tests.Roles;

/// <summary>
/// specs/roles-and-permissions.md, 3.5 (editable roles, task 4): an Org Admin makes, edits, disables and gives the
/// organisation's own roles; what a role may hold; the Organisation Admin role is protected; another organisation's role
/// is never reached. In organisation A, OrgAdminA is the only Org Admin.
/// </summary>
public sealed class RoleTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
{
    private const string _path = "/api/roles";

    private static readonly string[] _vehicleRead = ["vehicle:read"];
    private static readonly string[] _withRepeat = ["vehicle:read", "vehicle:read", "dashboard:read"];

    private ApiFactory _factory = null!; // Set in InitializeAsync, which xUnit runs before each test.
    private HttpClient _client = null!; // As above.
    private AuthTestData _data = null!; // As above.
    private string _token = null!; // OrgAdminA's. As above.

    public async Task InitializeAsync()
    {
        _factory = new ApiFactory(postgres.ConnectionString);
        _client = _factory.CreateClient(RefreshCookie.NoCookieJar);
        _data = await AuthTestData.CreateAsync(_factory, postgres.ConnectionString);
        _token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task TheCatalogueListsEveryPermissionUnderItsMenuForAnySignedInUser()
    {
        using var anonymous = await SendAsync(HttpMethod.Get, "/api/permissions", token: null);
        using var response = await SendAsync(HttpMethod.Get, "/api/permissions", await AuthTestData.SignInAsync(_client, _data.OrgUserA));

        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        var menus = (await response.Content.ReadFromJsonAsync<List<PermissionMenuResponse>>())!;
        Assert.Equal(Permissions.All.Select(p => p.Code), menus.SelectMany(m => m.Functions).Select(f => f.Code));
        var vehicles = menus.Single(m => m.Key == "vehicles").Functions;
        Assert.Equal(["vehicle:read", "vehicle:write", "vehicle_record:write", "vehicle:assign", "vehicle:return"], vehicles.Select(f => f.Code));
        Assert.Equal((null, "vehicle:read"), (vehicles[0].Requires, vehicles[3].Requires));
        Assert.Equal("platform", menus.Single(m => m.Key == "tenants").Functions.Single().Scope);
        Assert.Equal(["role:write", "user:write"], menus.SelectMany(m => m.Functions).Where(f => f.AdminOnly).Select(f => f.Code).Order());
        Assert.Equal(["vehicle:write", "vehicle:assign"], menus.SelectMany(m => m.Functions).Where(f => f.NeedsAllVehicles).Select(f => f.Code));
    }

    [Fact]
    public async Task AnOrganisationListsItsOwnCopiesOfTheTemplates()
    {
        var roles = await ListAsync(_token);
        var other = await ListAsync(await AuthTestData.SignInAsync(_client, _data.OrgAdminB));

        Assert.Equal(["Compliance Auditor", "Driver", "Fleet Manager", "Organisation Admin", "Organisation User"], roles.Select(r => r.Name));
        Assert.All(roles, role =>
        {
            Assert.Equal(role.Code, role.TemplateCode);
            Assert.Equal(("active", false), (role.Status, role.IsLocked));
            Assert.Equal(role.Code == "driver" ? "assigned" : "all", role.VehicleScope);
            Assert.Equal(SystemRoles.All.Single(r => r.Code == role.Code).Permissions.Order(StringComparer.Ordinal), role.Permissions);
        });
        Assert.Equal(["org_admin"], roles.Where(r => r.IsProtected).Select(r => r.Code));
        // The disabled user of organisation A holds org_user too, and is not counted.
        Assert.Equal((1, 1, 0), (Of(roles, "org_admin").ActiveUserCount, Of(roles, "org_user").ActiveUserCount, Of(roles, "fleet_manager").ActiveUserCount));
        Assert.Empty(roles.Select(r => r.Id).Intersect(other.Select(r => r.Id)));
    }

    [Fact]
    public async Task AUserGivenANewRoleCanDoOnlyWhatItAllows()
    {
        using var response = await SendAsync(HttpMethod.Post, _path, _token, new { name = "  Yard staff ", vehicleScope = "all", permissions = _withRepeat });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var role = (await response.Content.ReadFromJsonAsync<RoleResponse>())!;
        Assert.Equal($"{_path}/{role.Id}", response.Headers.Location!.AbsolutePath);
        Assert.Equal(("Yard staff", null, "active", false, 0), (role.Name, role.TemplateCode, role.Status, role.IsProtected, role.ActiveUserCount));
        Assert.Matches("^custom_[0-9a-f]{32}$", role.Code);
        Assert.Equal(["dashboard:read", "vehicle:read"], role.Permissions);

        await GiveAsync(_data.OrgUserA.Id, role.Id);
        var token = await AuthTestData.SignInAsync(_client, _data.OrgUserA);
        using var me = await AuthTestData.GetMeAsync(_client, token);
        var signedIn = (await me.Content.ReadFromJsonAsync<SignedInUserResponse>())!;
        Assert.Equal([new SignedInRole(role.Code, "Yard staff")], signedIn.Roles);
        Assert.Equal(role.Permissions, signedIn.Permissions);
        Assert.Equal(HttpStatusCode.OK, await StatusAsync("/api/vehicles", token));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync("/api/dashboard", token));
        foreach (var refused in new[] { "/api/todos", "/api/users", _path, "/api/platform/role-templates", "/api/platform/organisations" })
        {
            Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(refused, token));
        }

        Assert.Equal(1, (await GetRoleAsync(role.Id)).ActiveUserCount);
        using var filtered = await SendAsync(HttpMethod.Get, $"/api/users?role={role.Id}", _token);
        Assert.Equal(_data.OrgUserA.Id, Assert.Single((await filtered.Content.ReadFromJsonAsync<PagedResponse<UserResponse>>())!.Items).Id);
    }

    [Fact]
    public async Task AChangedRoleReachesASignedInUserAtTheirNextRefresh()
    {
        var role = await CreateAsync("Clerk", "vehicle:read");
        await GiveAsync(_data.OrgUserA.Id, role.Id);
        var session = await RefreshCookie.SignInAsync(_client, _data.OrgUserA);

        // Only the permissions change, so this also shows they alone move the version: the second write is stale.
        using var change = await PutAsync(role, "Clerk", "dashboard:read");
        using var stale = await PutAsync(role, "Clerk", "todo:read");

        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.Conflict), (change.StatusCode, stale.StatusCode));
        Assert.Equal(["dashboard:read"], (await GetRoleAsync(role.Id)).Permissions);
        Assert.Equal(HttpStatusCode.OK, await StatusAsync("/api/vehicles", session.AccessToken));
        using var refresh = await RefreshCookie.RefreshAsync(_client, session.RefreshToken);
        var renewed = await RefreshCookie.SessionFromAsync(refresh);
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync("/api/vehicles", renewed.AccessToken));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync("/api/dashboard", renewed.AccessToken));
    }

    [Fact]
    public async Task AFleetManagerEditsVehiclesAndReachesNeitherUsersNorRoles()
    {
        var manager = await AuthTestData.AddNamedAppUserAsync(_factory, _data.TenantA, "Fleet Manager", SystemRoles.FleetManager);
        var token = await AuthTestData.SignInAsync(_client, manager);

        // An empty body: 400 means the permission let the request through to its checks.
        using var create = await SendAsync(HttpMethod.Post, "/api/vehicles", token, new { });
        Assert.Equal(HttpStatusCode.BadRequest, create.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync("/api/users", token));
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(_path, token));
    }

    [Fact]
    public async Task AComplianceAuditorReadsEverythingAndWritesNothing()
    {
        var auditor = await AuthTestData.AddNamedAppUserAsync(_factory, _data.TenantA, "Auditor", SystemRoles.ComplianceAuditor);
        var token = await AuthTestData.SignInAsync(_client, auditor);

        foreach (var read in new[] { "/api/vehicles", "/api/dashboard", "/api/todos", "/api/users", _path })
        {
            Assert.Equal(HttpStatusCode.OK, await StatusAsync(read, token));
        }

        var id = Guid.NewGuid();
        foreach (var (method, path) in new[]
                 {
                     (HttpMethod.Post, "/api/vehicles"), (HttpMethod.Put, $"/api/vehicles/{id}"), (HttpMethod.Post, $"/api/vehicles/{id}/records"),
                     (HttpMethod.Post, $"/api/vehicles/{id}/status"), (HttpMethod.Post, $"/api/vehicles/{id}/odometer-readings"),
                     (HttpMethod.Post, $"/api/todos/{id}/done"), (HttpMethod.Post, $"/api/todos/{id}/dismiss"),
                     (HttpMethod.Post, $"/api/users/{id}/disable"), (HttpMethod.Post, $"/api/users/{id}/enable"),
                     (HttpMethod.Post, "/api/users"), (HttpMethod.Put, $"/api/users/{id}"), (HttpMethod.Post, $"/api/users/{id}/reset-password"),
                     (HttpMethod.Post, _path), (HttpMethod.Put, $"{_path}/{id}"), (HttpMethod.Post, $"{_path}/{id}/disable"), (HttpMethod.Post, $"{_path}/{id}/enable"),
                 })
        {
            using var refused = await SendAsync(method, path, token, new { });
            Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        }
    }

    [Theory]
    [InlineData("platform permission", "permissions")]
    [InlineData("unknown permission", "permissions")]
    [InlineData("null permission", "permissions")]
    [InlineData("no permission", "permissions")]
    [InlineData("user:write", "permissions")]
    [InlineData("role:write", "permissions")]
    [InlineData("no view permission", "permissions")]
    [InlineData("no scope", "vehicleScope")]
    [InlineData("unknown scope", "vehicleScope")]
    [InlineData("assigned with vehicle:write", "permissions")]
    [InlineData("assigned with vehicle:assign", "permissions")]
    [InlineData("template code", "code")]
    [InlineData("own code", "code")]
    [InlineData("blank name", "name")]
    [InlineData("long name", "name")]
    [InlineData("used name", "name")]
    public async Task AnInvalidRoleIsRefusedWithItsFieldNamedOnCreateAndOnEdit(string what, string field)
    {
        var existing = await CreateAsync("Existing", "vehicle:read");
        string[] ok = ["vehicle:read"];
        var (name, permissions, code) = what switch
        {
            "platform permission" => ("X", (string?[])["tenant:manage"], (string?)null),
            "unknown permission" => ("X", ["vehicle:fly"], null),
            "null permission" => ("X", [null], null),
            "no permission" => ("X", [], null),
            "user:write" => ("X", ["user:read", "user:write"], null),
            "role:write" => ("X", ["role:read", "role:write"], null),
            "no view permission" => ("X", ["vehicle:write"], null),
            "no scope" or "unknown scope" => ("X", ok, null),
            "assigned with vehicle:write" => ("X", ["vehicle:read", "vehicle:write"], null),
            "assigned with vehicle:assign" => ("X", ["vehicle:read", "vehicle:assign"], null),
            "template code" => ("X", ok, "driver"),
            "own code" => ("X", ok, "custom_mine"),
            "blank name" => (" ", ok, null),
            "long name" => (new string('n', 51), ok, null),
            _ => ("fleet MANAGER", ok, null),
        };

        var vehicleScope = what switch
        {
            "no scope" => null,
            "unknown scope" => "mine",
            _ => what.StartsWith("assigned", StringComparison.Ordinal) ? "assigned" : "all",
        };

        using var create = await SendAsync(HttpMethod.Post, _path, _token, new { name, vehicleScope, permissions, code });
        using var edit = await SendAsync(HttpMethod.Put, $"{_path}/{existing.Id}", _token, new { name, vehicleScope, permissions, code, rowVersion = existing.RowVersion });

        Assert.Equal((HttpStatusCode.BadRequest, HttpStatusCode.BadRequest), (create.StatusCode, edit.StatusCode));
        Assert.Equal([field], await ErrorKeysAsync(create));
        Assert.Equal([field], await ErrorKeysAsync(edit));
        Assert.Equivalent(existing, await GetRoleAsync(existing.Id), strict: true);
    }

    [Fact]
    public async Task TheOrganisationAdminRoleKeepsItsUsersAndRolesPermissionsAndCannotBeDisabled()
    {
        var admin = Of(await ListAsync(_token), "org_admin");

        foreach (var kept in new[] { "user:write", "role:write" })
        {
            using var without = await PutAsync(admin, admin.Name, [.. admin.Permissions.Except([kept])]);
            Assert.Equal(HttpStatusCode.BadRequest, without.StatusCode);
            Assert.Equal(["permissions"], await ErrorKeysAsync(without));
        }

        using var limited = await SendAsync(
            HttpMethod.Put, $"{_path}/{admin.Id}", _token, new { name = admin.Name, vehicleScope = "assigned", permissions = admin.Permissions, rowVersion = admin.RowVersion });
        Assert.Equal((HttpStatusCode.BadRequest, "vehicleScope"), (limited.StatusCode, Assert.Single(await ErrorKeysAsync(limited))));

        using var disable = await WriteAsync(admin, "disable");
        Assert.Equal((HttpStatusCode.BadRequest, "urn:fleetcheck:problem:protected-role"), (disable.StatusCode, await TypeAsync(disable)));

        // Its name and its other permissions may change.
        using var edit = await PutAsync(admin, "Boss", [.. admin.Permissions.Except(["report:generate"])]);
        var changed = (await edit.Content.ReadFromJsonAsync<RoleResponse>())!;
        Assert.Equal(("Boss", "org_admin", true), (changed.Name, changed.Code, changed.IsProtected));
        Assert.DoesNotContain("report:generate", changed.Permissions);
    }

    [Fact]
    public async Task ARoleInUseCannotBeDisabledAndADisabledRoleCannotBeGivenAndGrantsNothing()
    {
        var role = await CreateAsync("Seasonal", "vehicle:read");
        await GiveAsync(_data.OrgUserA.Id, role.Id);
        using (var inUse = await WriteAsync(role, "disable"))
        {
            Assert.Equal((HttpStatusCode.Conflict, "urn:fleetcheck:problem:role-in-use"), (inUse.StatusCode, await TypeAsync(inUse)));
        }

        // Once its only holder is disabled it can be, and they get nothing from it when they come back.
        await UserWriteAsync(_data.OrgUserA.Id, "disable");
        using (var disable = await WriteAsync(role, "disable"))
        {
            Assert.Equal("disabled", (await disable.Content.ReadFromJsonAsync<RoleResponse>())!.Status);
        }

        await UserWriteAsync(_data.OrgUserA.Id, "enable");
        var token = await AuthTestData.SignInAsync(_client, _data.OrgUserA);
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync("/api/vehicles", token));

        // Nobody else can be given it; its holder may keep it.
        var admin = await GetUserAsync(_data.OrgAdminA.Id);
        using var give = await PutUserAsync(admin, [.. admin.Roles.Select(r => r.Id), role.Id]);
        Assert.Equal(["roles"], await ErrorKeysAsync(give));
        using var keep = await PutUserAsync(await GetUserAsync(_data.OrgUserA.Id), [role.Id]);
        Assert.Equal(HttpStatusCode.OK, keep.StatusCode);

        using var enable = await WriteAsync(await GetRoleAsync(role.Id), "enable");
        Assert.Equal(HttpStatusCode.OK, enable.StatusCode);
        Assert.Equal(HttpStatusCode.OK, await StatusAsync("/api/vehicles", await AuthTestData.SignInAsync(_client, _data.OrgUserA)));
    }

    [Fact]
    public async Task ARoleIsNeverDisabledWhileItIsBeingGiven()
    {
        for (var i = 0; i < 10; i++)
        {
            var role = await CreateAsync($"Race {i}", "vehicle:read");
            var user = await GetUserAsync(_data.OrgUserA.Id);

            var give = PutUserAsync(user, [role.Id]);
            var disable = WriteAsync(role, "disable");
            using var given = await give;
            using var disabled = await disable;

            // One wins and the other is refused: an active user never ends up with a disabled role.
            var outcome = (given.StatusCode, disabled.StatusCode);
            Assert.True(outcome is (HttpStatusCode.OK, HttpStatusCode.Conflict) or (HttpStatusCode.BadRequest, HttpStatusCode.OK), outcome.ToString());
        }
    }

    [Theory]
    [InlineData("get")]
    [InlineData("edit")]
    [InlineData("disable")]
    [InlineData("enable")]
    public async Task AnotherOrganisationsRoleIsNotFoundAndUnchanged(string action)
    {
        var tokenB = await AuthTestData.SignInAsync(_client, _data.OrgAdminB);
        var roleOfB = await CreateAsync("Of B", tokenB, "vehicle:read");

        // With B's real row version, so nothing but the organisation refuses it.
        using var response = action switch
        {
            "get" => await SendAsync(HttpMethod.Get, $"{_path}/{roleOfB.Id}", _token),
            "edit" => await PutAsync(roleOfB, "Taken", "dashboard:read"),
            _ => await WriteAsync(roleOfB, action),
        };
        using var madeUp = await SendAsync(HttpMethod.Get, $"{_path}/{Guid.NewGuid()}", _token);

        Assert.Equal((HttpStatusCode.NotFound, HttpStatusCode.NotFound), (response.StatusCode, madeUp.StatusCode));
        Assert.Equivalent(roleOfB, await GetRoleAsync(roleOfB.Id, tokenB), strict: true);
    }

    [Fact]
    public async Task AnotherOrganisationsRoleCannotBeGivenOrFilteredBy()
    {
        var adminOfB = await AuthTestData.RoleIdAsync(_factory, _data.TenantB, SystemRoles.OrgAdmin);
        var user = await GetUserAsync(_data.OrgUserA.Id);

        using var edit = await PutUserAsync(user, [user.Roles[0].Id, adminOfB]);
        using var create = await SendAsync(HttpMethod.Post, "/api/users", _token, new { email = $"n-{Guid.NewGuid():N}@example.com", displayName = "N", roles = new[] { adminOfB } });
        using var madeUp = await PutUserAsync(user, [Guid.NewGuid()]);
        using var filter = await SendAsync(HttpMethod.Get, $"/api/users?role={adminOfB}", _token);

        // Word for word the answer a made-up ID gets, so it tells nothing about the other organisation.
        Assert.Equal(await RolesErrorAsync(madeUp), await RolesErrorAsync(edit));
        Assert.Equal(["roles"], await ErrorKeysAsync(create));
        Assert.Equal(0, (await filter.Content.ReadFromJsonAsync<PagedResponse<UserResponse>>())!.Total);
        Assert.Equivalent(user, await GetUserAsync(user.Id), strict: true);
    }

    [Fact]
    public async Task InASharedOrganisationTheTemplatesCopiesStayAndOwnRolesCanBeMade()
    {
        var shared = await AuthTestData.AddDemoAppUserAsync(_factory, _data.TenantA);
        var sharedToken = await AuthTestData.SignInAsync(_client, shared);
        var roles = await ListAsync(sharedToken);
        Assert.All(roles, r => Assert.True(r.IsLocked));

        // OrgAdminA is not a shared account: the rule goes by the organisation, not by who asks.
        foreach (var token in new[] { sharedToken, _token })
        {
            var manager = Of(roles, "fleet_manager");
            using var edit = await SendAsync(HttpMethod.Put, $"{_path}/{manager.Id}", token, new { name = "Broken", vehicleScope = "all", permissions = _vehicleRead, rowVersion = manager.RowVersion });
            using var disable = await SendAsync(HttpMethod.Post, $"{_path}/{manager.Id}/disable", token, new { rowVersion = manager.RowVersion });
            Assert.Equal((HttpStatusCode.Forbidden, HttpStatusCode.Forbidden), (edit.StatusCode, disable.StatusCode));
        }

        var own = await CreateAsync("Visitors", sharedToken, "vehicle:read");
        Assert.False(own.IsLocked);
        using var change = await SendAsync(HttpMethod.Put, $"{_path}/{own.Id}", sharedToken, new { name = "Guests", vehicleScope = "all", permissions = _vehicleRead, rowVersion = own.RowVersion });
        Assert.Equal(HttpStatusCode.OK, change.StatusCode);
    }

    [Fact]
    public async Task RoleChangesAreInTheOrganisationsAuditLog()
    {
        var role = await CreateAsync("Audited", "vehicle:read");
        using var change = await PutAsync(role, "Renamed", "dashboard:read");
        Assert.Equal(HttpStatusCode.OK, change.StatusCode);

        var rows = await AuditRows.OfEntityAsync(postgres.ConnectionString, role.Id);
        Assert.All(rows, r => Assert.Equal(("audit_log", _data.TenantA, _data.OrgAdminA.Id), (r.Table, r.TenantId, r.ActedBy)));
        Assert.Contains(rows, r => r.Fields.Any(f => f is { Field: "name", OldValue: "Audited", NewValue: "Renamed" }));
        var grants = (await AuditRows.AllAsync(postgres.ConnectionString))
            .Where(r => r.EntityType == "organisation_role_permission" && r.ActedBy == _data.OrgAdminA.Id
                && r.Fields.Any(f => f.Field == "organisation_role_id" && (f.NewValue ?? f.OldValue) == role.Id.ToString()))
            .ToList();
        Assert.Equal(3, grants.Count); // One granted on create; on the edit, one taken away and one granted.
    }

    private static RoleResponse Of(IEnumerable<RoleResponse> roles, string code) => roles.Single(r => r.Code == code);

    private async Task<List<RoleResponse>> ListAsync(string token)
    {
        using var response = await SendAsync(HttpMethod.Get, _path, token);
        return (await response.Content.ReadFromJsonAsync<List<RoleResponse>>())!;
    }

    private async Task<RoleResponse> GetRoleAsync(Guid id, string? token = null)
    {
        using var response = await SendAsync(HttpMethod.Get, $"{_path}/{id}", token ?? _token);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<RoleResponse>())!;
    }

    private Task<RoleResponse> CreateAsync(string name, string permission) => CreateAsync(name, _token, permission);

    private async Task<RoleResponse> CreateAsync(string name, string token, string permission)
    {
        using var response = await SendAsync(HttpMethod.Post, _path, token, new { name, vehicleScope = "all", permissions = new[] { permission } });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<RoleResponse>())!;
    }

    private Task<HttpResponseMessage> PutAsync(RoleResponse role, string name, params string[] permissions) =>
        SendAsync(HttpMethod.Put, $"{_path}/{role.Id}", _token, new { name, vehicleScope = role.VehicleScope, permissions, rowVersion = role.RowVersion });

    private Task<HttpResponseMessage> WriteAsync(RoleResponse role, string action) =>
        SendAsync(HttpMethod.Post, $"{_path}/{role.Id}/{action}", _token, new { rowVersion = role.RowVersion });

    private Task<UserResponse> GetUserAsync(Guid id) => Users.UserCalls.GetOneAsync(_client, _token, id);

    private Task<HttpResponseMessage> PutUserAsync(UserResponse user, Guid[] roles) =>
        SendAsync(HttpMethod.Put, $"/api/users/{user.Id}", _token, new { displayName = user.DisplayName, roles, rowVersion = user.RowVersion });

    private async Task GiveAsync(Guid userId, Guid roleId)
    {
        using var response = await PutUserAsync(await GetUserAsync(userId), [roleId]);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private async Task UserWriteAsync(Guid userId, string action)
    {
        var user = await GetUserAsync(userId);
        using var response = await SendAsync(HttpMethod.Post, $"/api/users/{userId}/{action}", _token, new { rowVersion = user.RowVersion });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private async Task<HttpStatusCode> StatusAsync(string path, string token)
    {
        using var response = await SendAsync(HttpMethod.Get, path, token);
        return response.StatusCode;
    }

    private static async Task<List<string>> ErrorKeysAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return [.. body.GetProperty("errors").EnumerateObject().Select(e => e.Name).Order(StringComparer.Ordinal)];
    }

    private static async Task<string> RolesErrorAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors").GetProperty("roles").GetRawText();

    private static async Task<string?> TypeAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("type").GetString();

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string? token, object? body = null)
    {
        using var request = new HttpRequestMessage(method, new Uri(path, UriKind.Relative));
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return await _client.SendAsync(request);
    }
}
