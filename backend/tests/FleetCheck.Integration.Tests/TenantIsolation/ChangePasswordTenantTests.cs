using System.Net;
using FleetCheck.Application.Auth;
using FleetCheck.Integration.Tests.Auth;
using Microsoft.Extensions.DependencyInjection;
using static FleetCheck.Integration.Tests.Auth.ChangePasswordCalls;

namespace FleetCheck.Integration.Tests.TenantIsolation;

/// <summary>
/// SPEC 7.1 rules 1 and 7 for <c>POST /api/auth/change-password</c> (FR-A3). The account is the signed-in one,
/// from the access token, read through the tenant filter; nothing in the request names it. The refresh cookie
/// sent can only keep a session of that same account, and another organisation's token is never touched.
/// Each test uses real IDs and tokens of organisation B, the strongest forgery available.
/// </summary>
public sealed class ChangePasswordTenantTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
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
    public async Task BsIdsInTheBodyAndQueryChangeAsOwnPasswordNotBs()
    {
        var a = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        var body = new
        {
            currentPassword = AuthTestData.Password,
            newPassword = NewPassword,
            userId = _data.OrgAdminB.Id,
            id = _data.OrgAdminB.Id,
            tenantId = _data.TenantB,
        };

        var query = $"userId={_data.OrgAdminB.Id}&id={_data.OrgAdminB.Id}&tenantId={_data.TenantB}";

        var answer = await ChangeAsync(_client, a, body, query: query);

        Assert.Equal(HttpStatusCode.NoContent, answer.Status);
        Assert.Equal(HttpStatusCode.OK, await SignInStatusAsync(_client, _data.OrgAdminB, AuthTestData.Password));
        Assert.Equal(HttpStatusCode.OK, await SignInStatusAsync(_client, _data.OrgAdminA, NewPassword));
    }

    [Fact]
    public async Task ATokenForBsUserInAsOrganisationFindsNoAccountAndChangesNothing()
    {
        // A token signed with the real key, naming B's user but organisation A: the user is read through A's
        // tenant filter, so B's row is not found and B's password stays.
        var forged = _factory.Services.GetRequiredService<IAccessTokenIssuer>().Issue(_data.OrgAdminB.Id, _data.TenantA, []).AccessToken;

        var answer = await ChangeAsync(_client, forged, Body());

        Assert.Equal(HttpStatusCode.Unauthorized, answer.Status);
        Assert.Equal(HttpStatusCode.OK, await SignInStatusAsync(_client, _data.OrgAdminB, AuthTestData.Password));
    }

    [Fact]
    public async Task BsRefreshCookieKeepsNoneOfAsSessionsAndBsSessionStays()
    {
        var a = await RefreshCookie.SignInAsync(_client, _data.OrgAdminA);
        var b = await RefreshCookie.SignInAsync(_client, _data.OrgAdminB);

        var answer = await ChangeAsync(_client, a.AccessToken, Body(), b.RefreshToken);

        Assert.Equal(HttpStatusCode.NoContent, answer.Status);
        Assert.Equal(0, await UnrevokedTokensAsync(postgres.ConnectionString, _data.OrgAdminA));
        Assert.Equal(1, await UnrevokedTokensAsync(postgres.ConnectionString, _data.OrgAdminB));
        Assert.Equal(HttpStatusCode.OK, await RefreshStatusAsync(_client, b.RefreshToken));
    }

    [Fact]
    public async Task ChangingAsPasswordLeavesBsSessionsAlone()
    {
        var a = await RefreshCookie.SignInAsync(_client, _data.OrgAdminA);
        var b = await RefreshCookie.SignInAsync(_client, _data.OrgAdminB);

        Assert.Equal(HttpStatusCode.NoContent, (await ChangeAsync(_client, a.AccessToken, Body(), a.RefreshToken)).Status);

        Assert.Equal(HttpStatusCode.OK, await RefreshStatusAsync(_client, b.RefreshToken));
    }
}
