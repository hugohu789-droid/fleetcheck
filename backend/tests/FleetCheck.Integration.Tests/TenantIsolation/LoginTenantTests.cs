using System.Net;
using System.Net.Http.Json;
using FleetCheck.Application.Auth;
using FleetCheck.Application.Common;
using FleetCheck.Integration.Tests.Auth;
using Microsoft.IdentityModel.JsonWebTokens;

namespace FleetCheck.Integration.Tests.TenantIsolation;

/// <summary>
/// SPEC 7.1 rule 1 for <c>POST /api/auth/login</c>: the organisation in the token comes from the account
/// found by email, never from the request. The strongest forgery is organisation B's real email and
/// password with organisation A's ID added everywhere a client could put it.
/// </summary>
public sealed class LoginTenantTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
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
    public async Task OrganisationBsUserGetsBsOrganisationAndPermissionsWhateverTenantTheRequestNames()
    {
        var forgedTenant = _data.TenantA.ToString();
        using var response = await _client.PostAsJsonAsync(
            new Uri($"/api/auth/login?tenantId={forgedTenant}&tenant_id={forgedTenant}", UriKind.Relative),
            new { email = _data.OrgAdminB.Email, password = AuthTestData.Password, tenantId = forgedTenant, tenant_id = forgedTenant });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<AccessTokenResponse>();
        Assert.NotNull(body);

        var token = new JsonWebToken(body.AccessToken);
        Assert.Equal(_data.OrgAdminB.Id.ToString(), token.Subject);
        Assert.Equal(_data.TenantB.ToString(), token.GetClaim(ClaimNames.TenantId).Value);
        Assert.Equal(
            _data.OrgAdminB.Permissions.Order(StringComparer.Ordinal),
            token.Claims.Where(c => c.Type == ClaimNames.Permission).Select(c => c.Value).Order(StringComparer.Ordinal));

        // And the token works only in B: /me shows B's user.
        using var me = await AuthTestData.GetMeAsync(_client, body.AccessToken);
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        var user = await me.Content.ReadFromJsonAsync<SignedInUserResponse>();
        Assert.Equal(_data.OrgAdminB.Id, user?.Id);
    }

}
