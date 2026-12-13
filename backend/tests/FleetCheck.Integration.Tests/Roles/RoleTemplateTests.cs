using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FleetCheck.Application.Authorization;
using FleetCheck.Application.Roles;
using FleetCheck.Integration.Tests.Auth;
using FleetCheck.Integration.Tests.Logs;
using Npgsql;

namespace FleetCheck.Integration.Tests.Roles;

/// <summary>
/// specs/roles-and-permissions.md, 3.4 and 3.5: the Super Admin edits the role templates; a change reaches only the
/// organisations created afterwards. The tests share one database, so each edits a template of its own.
/// </summary>
public sealed class RoleTemplateTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
{
    private const string _path = "/api/platform/role-templates";

    private static readonly string[] _vehicleRead = ["vehicle:read"];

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
    public async Task AChangedTemplateReachesOnlyOrganisationsCreatedAfterwards()
    {
        var template = await FindAsync(SystemRoles.FleetManager);

        using var change = await PutAsync(template, "Yard Manager", ["vehicle:read", "dashboard:read"], "assigned");
        using var stale = await PutAsync(template, "Other", ["vehicle:read"]);

        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.Conflict), (change.StatusCode, stale.StatusCode));
        var changed = (await change.Content.ReadFromJsonAsync<RoleTemplateResponse>())!;
        Assert.Equal(("Yard Manager", "fleet_manager", "assigned"), (changed.Name, changed.Code, changed.VehicleScope));
        Assert.Equal(["dashboard:read", "vehicle:read"], changed.Permissions);

        var existing = (await RolesAsync(await AuthTestData.SignInAsync(_client, _data.OrgAdminA))).Single(r => r.Code == "fleet_manager");
        Assert.Equal(("Fleet Manager", "all"), (existing.Name, existing.VehicleScope));
        Assert.Contains("vehicle:write", existing.Permissions);

        var created = (await RolesAsync(await NewOrganisationsAdminAsync())).Single(r => r.Code == "fleet_manager");
        Assert.Equal(("Yard Manager", "fleet_manager", "assigned"), (created.Name, created.TemplateCode, created.VehicleScope));
        Assert.Equal(changed.Permissions, created.Permissions);

        var rows = await AuditRows.OfEntityAsync(postgres.ConnectionString, template.Id);
        Assert.Contains(rows, r => r.Table == "platform_audit_log" && r.ActedBy == _data.SuperAdmin.Id && r.Fields.Any(f => f is { Field: "name", NewValue: "Yard Manager" }));
    }

    [Fact]
    public async Task OfTwoChangesAtOnceTheSecondIsAConflict()
    {
        // Both add the same permission with the same version, and wait on the template's row, which the test holds.
        var template = await FindAsync(SystemRoles.Driver);
        string[] permissions = [.. template.Permissions, "driver:read"];
        await using var holder = new NpgsqlConnection(postgres.ConnectionString);
        await holder.OpenAsync();
        await using var transaction = await holder.BeginTransactionAsync();
        await using (var lockRow = new NpgsqlCommand("SELECT id FROM role WHERE id = @id FOR UPDATE", holder, transaction))
        {
            lockRow.Parameters.AddWithValue("id", template.Id);
            await lockRow.ExecuteScalarAsync();
        }

        var changes = new[] { PutAsync(template, template.Name, permissions), PutAsync(template, template.Name, permissions) };
        await TestDatabases.WaitForLockWaitsAsync(postgres.ConnectionString, "FROM role WHERE id", count: 2);
        await transaction.CommitAsync();
        var responses = await Task.WhenAll(changes);

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], responses.Select(r => r.StatusCode).Order());
        Assert.Contains("driver:read", (await FindAsync(SystemRoles.Driver)).Permissions);
        Array.ForEach(responses, r => r.Dispose());
    }

    [Fact]
    public async Task TheRulesOfARoleApplyToATemplateToo()
    {
        var admin = await FindAsync(SystemRoles.OrgAdmin);
        var auditor = await FindAsync(SystemRoles.ComplianceAuditor);
        Assert.Equal((true, false), (admin.IsProtected, auditor.IsProtected));

        using var withoutUsers = await PutAsync(admin, admin.Name, [.. admin.Permissions.Except(["user:write"])]);
        using var withUsers = await PutAsync(auditor, auditor.Name, [.. auditor.Permissions, "user:write"]);
        using var platform = await PutAsync(auditor, auditor.Name, ["tenant:manage"]);
        using var limitedAdmin = await PutAsync(admin, admin.Name, [.. admin.Permissions], "assigned");
        using var limitedWriter = await PutAsync(auditor, auditor.Name, ["vehicle:read", "vehicle:assign"], "assigned");
        using var usedName = await PutAsync(auditor, "ORGANISATION USER", ["vehicle:read"]);
        using var code = await SendAsync(HttpMethod.Put, $"{_path}/{auditor.Id}", _token, new { name = "X", code = "x", vehicleScope = "all", permissions = _vehicleRead, rowVersion = auditor.RowVersion });

        Assert.Equal("permissions", await ErrorKeyAsync(withoutUsers));
        Assert.Equal("permissions", await ErrorKeyAsync(withUsers));
        Assert.Equal("permissions", await ErrorKeyAsync(platform));
        Assert.Equal("vehicleScope", await ErrorKeyAsync(limitedAdmin));
        Assert.Equal("permissions", await ErrorKeyAsync(limitedWriter));
        Assert.Equal("name", await ErrorKeyAsync(usedName));
        Assert.Equal("code", await ErrorKeyAsync(code));
        Assert.Equivalent(auditor, await FindAsync(SystemRoles.ComplianceAuditor), strict: true);
    }

    [Fact]
    public async Task ThePlatformRoleIsNotATemplate()
    {
        var superAdmin = await AuthTestData.PlatformRoleIdAsync(_factory);

        using var get = await SendAsync(HttpMethod.Get, $"{_path}/{superAdmin}", _token);
        using var put = await SendAsync(HttpMethod.Put, $"{_path}/{superAdmin}", _token, new { name = "X", vehicleScope = "all", permissions = _vehicleRead, rowVersion = 1 });

        Assert.Equal((HttpStatusCode.NotFound, HttpStatusCode.NotFound), (get.StatusCode, put.StatusCode));
        Assert.DoesNotContain(await ListAsync(), t => t.Code == SystemRoles.SuperAdmin);
    }

    [Fact]
    public async Task AnOrganisationUserReachesNoTemplateAndTheSuperAdminNoOrganisationsRoles()
    {
        var template = await FindAsync(SystemRoles.OrgUser);
        var orgAdmin = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);

        using var list = await SendAsync(HttpMethod.Get, _path, orgAdmin);
        using var get = await SendAsync(HttpMethod.Get, $"{_path}/{template.Id}", orgAdmin);
        using var put = await SendAsync(HttpMethod.Put, $"{_path}/{template.Id}", orgAdmin, new { name = "X", vehicleScope = "all", permissions = _vehicleRead, rowVersion = template.RowVersion });
        using var roles = await SendAsync(HttpMethod.Get, "/api/roles", _token);

        Assert.All([list, get, put, roles], r => Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode));
    }

    /// <summary>Creates an organisation through the API and signs its first Org Admin in, with a password of their own.</summary>
    private async Task<string> NewOrganisationsAdminAsync()
    {
        var email = $"first-{Guid.NewGuid():N}@example.com";
        var address = new { line1 = "1 Quay Street", city = "Auckland", postcode = "1010", country = "NZ" };
        using var create = await SendAsync(HttpMethod.Post, "/api/platform/organisations", _token, new
        {
            tradingName = "New Freight",
            legalName = "New Freight Limited",
            jurisdictionCode = "NZ",
            timeZone = "Pacific/Auckland",
            currency = "NZD",
            primaryContact = new { name = "Contact", email = "contact@example.com" },
            billingEmail = "billing@example.com",
            physicalAddress = address,
            firstAdmin = new { email, displayName = "First Admin" },
        });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var body = await create.Content.ReadFromJsonAsync<JsonElement>();
        var temporary = body.GetProperty("firstAdmin").GetProperty("temporaryPassword").GetString();

        async Task<string> SignInAsync(string? password)
        {
            using var login = await SendAsync(HttpMethod.Post, "/api/auth/login", token: null, new { email, password });
            login.EnsureSuccessStatusCode();
            return (await RefreshCookie.SessionFromAsync(login)).AccessToken;
        }

        const string own = "My-own-password-7";
        using var changePassword = await SendAsync(HttpMethod.Post, "/api/auth/change-password", await SignInAsync(temporary), new { currentPassword = temporary, newPassword = own });
        Assert.Equal(HttpStatusCode.NoContent, changePassword.StatusCode);
        return await SignInAsync(own);
    }

    private async Task<List<RoleResponse>> RolesAsync(string token)
    {
        using var response = await SendAsync(HttpMethod.Get, "/api/roles", token);
        return (await response.Content.ReadFromJsonAsync<List<RoleResponse>>())!;
    }

    private async Task<List<RoleTemplateResponse>> ListAsync()
    {
        using var response = await SendAsync(HttpMethod.Get, _path, _token);
        return (await response.Content.ReadFromJsonAsync<List<RoleTemplateResponse>>())!;
    }

    private async Task<RoleTemplateResponse> FindAsync(string code) => (await ListAsync()).Single(t => t.Code == code);

    private Task<HttpResponseMessage> PutAsync(RoleTemplateResponse template, string name, string[] permissions, string? vehicleScope = null) =>
        SendAsync(HttpMethod.Put, $"{_path}/{template.Id}", _token, new { name, vehicleScope = vehicleScope ?? template.VehicleScope, permissions, rowVersion = template.RowVersion });

    private static async Task<string> ErrorKeyAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        return Assert.Single((await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors").EnumerateObject()).Name;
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
            request.Content = JsonContent.Create(body);
        }

        return await _client.SendAsync(request);
    }
}
