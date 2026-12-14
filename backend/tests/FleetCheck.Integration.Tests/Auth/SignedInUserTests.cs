using System.Net;
using System.Net.Http.Json;
using FleetCheck.Application.Auth;
using FleetCheck.Application.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace FleetCheck.Integration.Tests.Auth;

/// <summary>
/// <c>GET /api/auth/me</c>: the signed-in user and their permissions (task 4, SPEC 3.2), read from the
/// database for the user and organisation the token names.
/// </summary>
public sealed class SignedInUserTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
{
    private ApiFactory _factory = null!; // Set in InitializeAsync, which xUnit runs before each test.
    private HttpClient _client = null!; // As above.
    private AuthTestData _data = null!; // As above.

    public async Task InitializeAsync()
    {
        _factory = new ApiFactory(postgres.ConnectionString);
        _client = _factory.CreateClient();
        _data = await AuthTestData.CreateAsync(_factory, postgres.ConnectionString);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task AnOrgAdminSeesThemselvesWithTheirRoleAndPermissions()
    {
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);

        using var response = await AuthTestData.GetMeAsync(_client, token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var me = await response.Content.ReadFromJsonAsync<SignedInUserResponse>();
        Assert.NotNull(me);
        Assert.Equal(_data.OrgAdminA.Id, me.Id);
        Assert.Equal(_data.OrgAdminA.Email, me.Email);
        Assert.Equal($"User {_data.OrgAdminA.Email}", me.DisplayName);
        Assert.False(me.IsPlatformUser);
        Assert.Equal([new SignedInRole(SystemRoles.OrgAdmin, "Organisation Admin")], me.Roles);
        Assert.Equal(_data.OrgAdminA.Permissions.Order(StringComparer.Ordinal), me.Permissions.Order(StringComparer.Ordinal));
        Assert.Equal(_data.OrganisationAName, me.OrganisationName);
        Assert.Equal("Pacific/Auckland", me.TimeZone);
        Assert.False(me.IsDemo);
    }

    [Fact]
    public async Task TheTimeZoneIsTheUsersOwnOrganisations()
    {
        await TestDatabases.ExecuteAsync(
            postgres.ConnectionString, "UPDATE tenant SET time_zone = 'Australia/Sydney' WHERE id = @id", new Npgsql.NpgsqlParameter("id", _data.TenantA));

        foreach (var (account, timeZone) in new[] { (_data.OrgAdminA, "Australia/Sydney"), (_data.OrgAdminB, "Pacific/Auckland") })
        {
            using var response = await AuthTestData.GetMeAsync(_client, await AuthTestData.SignInAsync(_client, account));
            Assert.Equal(timeZone, (await response.Content.ReadFromJsonAsync<SignedInUserResponse>())!.TimeZone);
        }
    }

    [Fact]
    public async Task ASuperAdminSeesThemselvesAsAPlatformUser()
    {
        var token = await AuthTestData.SignInAsync(_client, _data.SuperAdmin);

        using var response = await AuthTestData.GetMeAsync(_client, token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var me = await response.Content.ReadFromJsonAsync<SignedInUserResponse>();
        Assert.NotNull(me);
        Assert.Equal(_data.SuperAdmin.Id, me.Id);
        Assert.True(me.IsPlatformUser);
        Assert.Equal([new SignedInRole(SystemRoles.SuperAdmin, "Super Admin")], me.Roles);
        Assert.Equal(_data.SuperAdmin.Permissions.Order(StringComparer.Ordinal), me.Permissions.Order(StringComparer.Ordinal));
        Assert.Null(me.OrganisationName); // A Super Admin belongs to no organisation (SPEC 3.1).
        Assert.Null(me.TimeZone);
        Assert.False(me.IsDemo);
    }

    [Fact]
    public async Task WithoutATokenItIs401()
    {
        using var response = await AuthTestData.GetMeAsync(_client, token: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task PermissionsComeFromTheDatabaseNotFromTheToken()
    {
        // A correctly signed token for the Org User that claims an Org Admin permission as well.
        var issuer = _factory.Services.GetRequiredService<IAccessTokenIssuer>();
        var token = issuer.Issue(_data.OrgUserA.Id, _data.TenantA, [.. _data.OrgUserA.Permissions, Permissions.UserWrite]).AccessToken;

        using var response = await AuthTestData.GetMeAsync(_client, token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var me = await response.Content.ReadFromJsonAsync<SignedInUserResponse>();
        Assert.NotNull(me);
        Assert.DoesNotContain(Permissions.UserWrite, me.Permissions);
        Assert.Equal(_data.OrgUserA.Permissions.Order(StringComparer.Ordinal), me.Permissions.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task AUserDisabledAfterSigningInGets401()
    {
        var token = await AuthTestData.SignInAsync(_client, _data.OrgUserA);
        await AuthTestData.DisableAsync(postgres.ConnectionString, _data.OrgUserA);

        using var response = await AuthTestData.GetMeAsync(_client, token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ASuperAdminDisabledAfterSigningInGets401()
    {
        var token = await AuthTestData.SignInAsync(_client, _data.SuperAdmin);
        await AuthTestData.DisableAsync(postgres.ConnectionString, _data.SuperAdmin);

        using var response = await AuthTestData.GetMeAsync(_client, token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
