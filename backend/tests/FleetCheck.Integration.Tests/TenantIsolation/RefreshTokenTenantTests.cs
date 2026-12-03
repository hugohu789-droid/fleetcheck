using System.Net;
using FleetCheck.Application.Common;
using FleetCheck.Integration.Tests.Auth;
using Microsoft.IdentityModel.JsonWebTokens;

namespace FleetCheck.Integration.Tests.TenantIsolation;

/// <summary>
/// SPEC 7.1 rules 1, 2 and 7 for <c>POST /api/auth/refresh</c> and <c>POST /api/auth/logout</c>. Refresh
/// finds the token by its hash in every organisation (SignInLookup), so the organisation must come from the
/// token found, never from the request; logout acts only on the signed-in user's own token. Each test uses
/// real tokens of another organisation or user, the strongest forgery available.
/// </summary>
public sealed class RefreshTokenTenantTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
{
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
    public async Task BsRefreshTokenGivesBsOrganisationWhateverTenantTheRequestNames()
    {
        var b = await RefreshCookie.SignInAsync(_client, _data.OrgAdminB);

        using var response = await RefreshCookie.RefreshAsync(
            _client, b.RefreshToken, uri: new Uri($"/api/auth/refresh?tenantId={_data.TenantA}&tenant_id={_data.TenantA}", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var token = new JsonWebToken((await RefreshCookie.SessionFromAsync(response)).AccessToken);
        Assert.Equal(_data.OrgAdminB.Id.ToString(), token.Subject);
        Assert.Equal(_data.TenantB.ToString(), token.GetClaim(ClaimNames.TenantId).Value);
        Assert.Equal(
            _data.OrgAdminB.Permissions.Order(StringComparer.Ordinal),
            token.Claims.Where(c => c.Type == ClaimNames.Permission).Select(c => c.Value).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task RefreshingBsTokenWhileSignedInAsAIsRefusedAndLeavesBsTokenWorking()
    {
        var a = await RefreshCookie.SignInAsync(_client, _data.OrgAdminA);
        var b = await RefreshCookie.SignInAsync(_client, _data.OrgAdminB);

        using var response = await RefreshCookie.RefreshAsync(_client, b.RefreshToken, accessToken: a.AccessToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Null(RefreshCookie.From(response));
        using var bAlone = await RefreshCookie.RefreshAsync(_client, b.RefreshToken);
        Assert.Equal(HttpStatusCode.OK, bAlone.StatusCode);
    }

    [Fact]
    public async Task LogoutAsADoesNotRevokeBsToken()
    {
        var a = await RefreshCookie.SignInAsync(_client, _data.OrgAdminA);
        var b = await RefreshCookie.SignInAsync(_client, _data.OrgAdminB);

        using var logout = await RefreshCookie.LogoutAsync(_client, a.AccessToken, b.RefreshToken);

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        using var refresh = await RefreshCookie.RefreshAsync(_client, b.RefreshToken);
        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
    }

    [Fact]
    public async Task LogoutAsAnotherUserOfTheSameOrganisationDoesNotRevokeTheToken()
    {
        var user = await RefreshCookie.SignInAsync(_client, _data.OrgUserA);
        var admin = await RefreshCookie.SignInAsync(_client, _data.OrgAdminA);

        using var logout = await RefreshCookie.LogoutAsync(_client, user.AccessToken, admin.RefreshToken);

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        using var refresh = await RefreshCookie.RefreshAsync(_client, admin.RefreshToken);
        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
    }

    [Fact]
    public async Task LogoutAsTheSuperAdminDoesNotRevokeAnOrganisationUsersToken()
    {
        var super = await RefreshCookie.SignInAsync(_client, _data.SuperAdmin);
        var a = await RefreshCookie.SignInAsync(_client, _data.OrgAdminA);

        using var logout = await RefreshCookie.LogoutAsync(_client, super.AccessToken, a.RefreshToken);

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        using var refresh = await RefreshCookie.RefreshAsync(_client, a.RefreshToken);
        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
    }

    [Fact]
    public async Task LogoutAsAnOrganisationUserDoesNotRevokeTheSuperAdminsToken()
    {
        var a = await RefreshCookie.SignInAsync(_client, _data.OrgAdminA);
        var super = await RefreshCookie.SignInAsync(_client, _data.SuperAdmin);

        using var logout = await RefreshCookie.LogoutAsync(_client, a.AccessToken, super.RefreshToken);

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        using var refresh = await RefreshCookie.RefreshAsync(_client, super.RefreshToken);
        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
    }
}
