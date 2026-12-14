using System.Net;
using System.Text.Json;
using FleetCheck.Api.Auth;
using FleetCheck.Application.Auth;
using FleetCheck.Infrastructure.Persistence;
using FleetCheck.Integration.Tests.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static FleetCheck.Integration.Tests.Auth.ChangePasswordCalls;
using static FleetCheck.Integration.Tests.Logs.SignInRequests;

namespace FleetCheck.Integration.Tests.Logs;

/// <summary>
/// SPEC FR-L2, sign-out and password changes: a sign-out writes one row, with or without a refresh cookie; a
/// password change writes its row in the change's own transaction; each refusal writes one row with its reason,
/// kept when the change rolls back; over the rate limit, one row per account and window. All in the signed-in
/// account's own log, from its access token, with the real client IP and the user agent.
/// </summary>
public sealed class SecurityLogPasswordAndSignOutTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
{
    private const string _wrong = "Not-the-password-9";
    private readonly FailingLogInsert _failingInsert = new();
    private ApiFactory _factory = null!; // Set in InitializeAsync, which xUnit runs before each test.
    private TestServer _server = null!; // As above.
    private HttpClient _client = null!; // As above.
    private AuthTestData _data = null!; // As above.

    public async Task InitializeAsync()
    {
        // A new factory per test, so each test starts with fresh rate limits.
        _factory = new ApiFactory(postgres.ConnectionString, services =>
            services.ConfigureDbContext<FleetCheckDbContext>(options => options.AddInterceptors(_failingInsert)));
        _server = _factory.Server;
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
    public async Task ASignOutIsRecordedInTheOrganisationsLogWithTheClientAndUserAgent()
    {
        var session = await RefreshCookie.SignInAsync(_client, _data.OrgAdminA);
        var userAgent = SecurityLogRows.NewUserAgent();

        var (status, _) = await LogoutAsync(session.AccessToken, session.RefreshToken, userAgent);

        Assert.Equal(StatusCodes.Status204NoContent, status);
        var row = Assert.Single(await SecurityLogRows.WithUserAgentAsync(postgres.ConnectionString, userAgent));
        Assert.Equal(("security_log", _data.TenantA, _data.OrgAdminA.Id), (row.Table, row.TenantId, row.UserId));
        Assert.Equal(("SignedOut", (string?)null), (row.Event, row.Reason));
        Assert.Equal(IPAddress.Parse(Client), row.ClientIp);
        Assert.Equal(0, await UnrevokedTokensAsync(postgres.ConnectionString, _data.OrgAdminA));
    }

    [Fact]
    public async Task ASignOutWithNoCookieIsRecordedToo()
    {
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        var userAgent = SecurityLogRows.NewUserAgent();

        var (status, _) = await LogoutAsync(token, refreshToken: null, userAgent);

        Assert.Equal(StatusCodes.Status204NoContent, status);
        var row = Assert.Single(await SecurityLogRows.WithUserAgentAsync(postgres.ConnectionString, userAgent));
        Assert.Equal(("security_log", _data.OrgAdminA.Id, "SignedOut"), (row.Table, row.UserId, row.Event));
    }

    [Fact]
    public async Task TheSuperAdminsSignOutIsRecordedInThePlatformLog()
    {
        var session = await RefreshCookie.SignInAsync(_client, _data.SuperAdmin);
        var userAgent = SecurityLogRows.NewUserAgent();

        await LogoutAsync(session.AccessToken, session.RefreshToken, userAgent);

        var row = Assert.Single(await SecurityLogRows.WithUserAgentAsync(postgres.ConnectionString, userAgent));
        Assert.Equal(("platform_security_log", (Guid?)null, _data.SuperAdmin.Id, "SignedOut"), (row.Table, row.TenantId, row.UserId, row.Event));
    }

    [Fact]
    public async Task APasswordChangeIsRecordedInTheOrganisationsLog()
    {
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        var userAgent = SecurityLogRows.NewUserAgent();

        var (status, _) = await ChangeAsync(token, Body(), userAgent);

        Assert.Equal(StatusCodes.Status204NoContent, status);
        var row = Assert.Single(await SecurityLogRows.WithUserAgentAsync(postgres.ConnectionString, userAgent));
        Assert.Equal(("security_log", _data.TenantA, _data.OrgAdminA.Id), (row.Table, row.TenantId, row.UserId));
        Assert.Equal(("PasswordChanged", (string?)null), (row.Event, row.Reason));
        Assert.Equal(IPAddress.Parse(Client), row.ClientIp);
    }

    [Fact]
    public async Task TheSuperAdminsPasswordChangeAndRefusalAreRecordedInThePlatformLog()
    {
        var token = await AuthTestData.SignInAsync(_client, _data.SuperAdmin);
        var refusedAgent = SecurityLogRows.NewUserAgent();
        var changedAgent = SecurityLogRows.NewUserAgent();

        await ChangeAsync(token, Body(currentPassword: _wrong), refusedAgent);
        await ChangeAsync(token, Body(), changedAgent);

        var refused = Assert.Single(await SecurityLogRows.WithUserAgentAsync(postgres.ConnectionString, refusedAgent));
        Assert.Equal(("platform_security_log", _data.SuperAdmin.Id, "PasswordChangeRefused", "WrongCurrentPassword"), (refused.Table, refused.UserId, refused.Event, refused.Reason));
        var changed = Assert.Single(await SecurityLogRows.WithUserAgentAsync(postgres.ConnectionString, changedAgent));
        Assert.Equal(("platform_security_log", _data.SuperAdmin.Id, "PasswordChanged"), (changed.Table, changed.UserId, changed.Event));
    }

    [Fact]
    public async Task WhenTheRowCannotBeSavedThePasswordIsNotChanged()
    {
        // The row is saved in the change's own transaction: no changed password without its row (FR-L2).
        var session = await RefreshCookie.SignInAsync(_client, _data.OrgAdminA);
        var userAgent = SecurityLogRows.NewUserAgent();
        _failingInsert.Armed = true;

        var (status, _) = await ChangeAsync(session.AccessToken, Body(), userAgent, session.RefreshToken);

        _failingInsert.Armed = false;
        Assert.Equal(StatusCodes.Status500InternalServerError, status);
        Assert.Empty(await SecurityLogRows.WithUserAgentAsync(postgres.ConnectionString, userAgent));
        Assert.Equal(HttpStatusCode.OK, await SignInStatusAsync(_client, _data.OrgAdminA, AuthTestData.Password));
        Assert.Equal(HttpStatusCode.OK, await RefreshStatusAsync(_client, session.RefreshToken));
    }

    [Fact]
    public async Task AWrongCurrentPasswordIsRecordedAndKeptThoughTheChangeRollsBack()
    {
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        var userAgent = SecurityLogRows.NewUserAgent();

        var (status, _) = await ChangeAsync(token, Body(currentPassword: _wrong), userAgent);

        // A 400 from the use case, not the request checks: one row, with its own reason and no InvalidRequest row.
        Assert.Equal(StatusCodes.Status400BadRequest, status);
        var row = Assert.Single(await SecurityLogRows.WithUserAgentAsync(postgres.ConnectionString, userAgent));
        Assert.Equal(("security_log", _data.TenantA, _data.OrgAdminA.Id), (row.Table, row.TenantId, row.UserId));
        Assert.Equal(("PasswordChangeRefused", "WrongCurrentPassword"), (row.Event, row.Reason));
        Assert.Equal(HttpStatusCode.OK, await SignInStatusAsync(_client, _data.OrgAdminA, AuthTestData.Password));
    }

    [Fact]
    public async Task ADemoAccountsAttemptIsRecorded()
    {
        var demo = await AuthTestData.AddDemoAppUserAsync(_factory, _data.TenantA);
        var token = await AuthTestData.SignInAsync(_client, demo);
        var userAgent = SecurityLogRows.NewUserAgent();

        var (status, _) = await ChangeAsync(token, Body(), userAgent);

        Assert.Equal(StatusCodes.Status403Forbidden, status);
        var row = Assert.Single(await SecurityLogRows.WithUserAgentAsync(postgres.ConnectionString, userAgent));
        Assert.Equal(("security_log", _data.TenantA, demo.Id), (row.Table, row.TenantId, row.UserId));
        Assert.Equal(("PasswordChangeRefused", "DemoAccount"), (row.Event, row.Reason));
        Assert.Equal(HttpStatusCode.OK, await SignInStatusAsync(_client, demo, AuthTestData.Password));
    }

    [Fact]
    public async Task ATokenWhoseAccountIsNotFoundIsRecordedWithItsUser()
    {
        // A token signed with the real key for a user the organisation does not have (as after a user is removed).
        var missing = Guid.CreateVersion7();
        var token = _factory.Services.GetRequiredService<IAccessTokenIssuer>().Issue(missing, _data.TenantA, []).AccessToken;
        var userAgent = SecurityLogRows.NewUserAgent();

        var (status, _) = await ChangeAsync(token, Body(), userAgent);

        Assert.Equal(StatusCodes.Status401Unauthorized, status);
        var row = Assert.Single(await SecurityLogRows.WithUserAgentAsync(postgres.ConnectionString, userAgent));
        Assert.Equal(("security_log", _data.TenantA, missing), (row.Table, row.TenantId, row.UserId));
        Assert.Equal(("PasswordChangeRefused", "AccountNotFound"), (row.Event, row.Reason));
    }

    [Fact]
    public async Task AValidatorFailureIsRecordedAsInvalidRequest()
    {
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        var userAgent = SecurityLogRows.NewUserAgent();

        var (status, _) = await PostAsync(_server, "/api/auth/change-password", JsonSerializer.Serialize(new { currentPassword = AuthTestData.Password }, JsonSerializerOptions.Web), userAgent, accessToken: token);

        Assert.Equal(StatusCodes.Status400BadRequest, status);
        var row = Assert.Single(await SecurityLogRows.WithUserAgentAsync(postgres.ConnectionString, userAgent));
        Assert.Equal(("security_log", _data.OrgAdminA.Id, "PasswordChangeRefused", "InvalidRequest"), (row.Table, row.UserId, row.Event, row.Reason));
        Assert.Equal(IPAddress.Parse(Client), row.ClientIp);
    }

    [Theory]
    [InlineData("{")]
    [InlineData("")]
    [InlineData("[]")]
    public async Task ABodyThatDoesNotBindIsRecordedAsInvalidRequest(string body)
    {
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        var userAgent = SecurityLogRows.NewUserAgent();

        var (status, _) = await PostAsync(_server, "/api/auth/change-password", body, userAgent, accessToken: token);

        Assert.Equal(StatusCodes.Status400BadRequest, status);
        var row = Assert.Single(await SecurityLogRows.WithUserAgentAsync(postgres.ConnectionString, userAgent));
        Assert.Equal(("security_log", "PasswordChangeRefused", "InvalidRequest"), (row.Table, row.Event, row.Reason));
    }

    [Theory]
    [InlineData("text/plain", false)]
    [InlineData(null, false)]
    [InlineData("text/plain", true)]
    [InlineData(null, true)]
    public async Task AnUnsupportedContentTypeIsRecordedAsInvalidRequestInTheAccountsOwnLog(string? contentType, bool superAdmin)
    {
        // [ApiController]'s own 415, for a content type the API does not read (none included): the body is not read.
        var account = superAdmin ? _data.SuperAdmin : _data.OrgAdminA;
        var token = await AuthTestData.SignInAsync(_client, account);
        var userAgent = SecurityLogRows.NewUserAgent();

        var (status, _) = await PostAsync(_server, "/api/auth/change-password", JsonSerializer.Serialize(Body(), JsonSerializerOptions.Web), userAgent, accessToken: token, contentType: contentType);

        Assert.Equal(StatusCodes.Status415UnsupportedMediaType, status);
        var row = Assert.Single(await SecurityLogRows.WithUserAgentAsync(postgres.ConnectionString, userAgent));
        Assert.Equal(
            superAdmin ? ("platform_security_log", (Guid?)null, account.Id) : ("security_log", (Guid?)_data.TenantA, account.Id),
            (row.Table, row.TenantId, row.UserId));
        Assert.Equal(("PasswordChangeRefused", "InvalidRequest"), (row.Event, row.Reason));
        Assert.Equal(IPAddress.Parse(Client), row.ClientIp);
        Assert.Equal(HttpStatusCode.OK, await SignInStatusAsync(_client, account, AuthTestData.Password));
    }

    [Fact]
    public async Task AttemptsWithAnUnsupportedContentTypeUseTheAccountsPermits()
    {
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        var userAgent = SecurityLogRows.NewUserAgent();
        var body = JsonSerializer.Serialize(Body(), JsonSerializerOptions.Web);
        for (var i = 0; i < ChangePasswordRateLimiter.PerAccount; i++)
        {
            Assert.Equal(StatusCodes.Status415UnsupportedMediaType, (await PostAsync(_server, "/api/auth/change-password", body, userAgent, accessToken: token, contentType: "text/plain")).Status);
        }

        // A well-formed sixth is over the account's limit: the five 415s each used a permit (SPEC FR-A3).
        Assert.Equal(StatusCodes.Status429TooManyRequests, (await PostAsync(_server, "/api/auth/change-password", body, userAgent, accessToken: token)).Status);
        Assert.Equal(HttpStatusCode.OK, await SignInStatusAsync(_client, _data.OrgAdminA, AuthTestData.Password));
    }

    [Fact]
    public async Task OverTheLimitOneRowIsRecordedPerAccountWhateverTheNumberOfRefusals()
    {
        var tokenA = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        var tokenUser = await AuthTestData.SignInAsync(_client, _data.OrgUserA);
        var userAgent = SecurityLogRows.NewUserAgent();
        foreach (var token in new[] { tokenA, tokenUser })
        {
            for (var i = 0; i < 5; i++)
            {
                Assert.Equal(StatusCodes.Status400BadRequest, (await ChangeAsync(token, Body(currentPassword: _wrong), userAgent)).Status);
            }
        }

        // Three refusals for the first account, then two at once for the second: one row each.
        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(StatusCodes.Status429TooManyRequests, (await ChangeAsync(tokenA, Body(), userAgent)).Status);
        }

        var together = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => ChangeAsync(tokenUser, Body(), userAgent)));
        Assert.All(together, t => Assert.Equal(StatusCodes.Status429TooManyRequests, t.Status));

        var limited = (await SecurityLogRows.WithUserAgentAsync(postgres.ConnectionString, userAgent)).Where(r => r.Reason == "RateLimited").ToList();
        Assert.Equal(2, limited.Count);
        Assert.All(limited, r => Assert.Equal(("security_log", _data.TenantA, "PasswordChangeRefused"), (r.Table, r.TenantId, r.Event)));
        Assert.Equal([_data.OrgAdminA.Id, _data.OrgUserA.Id], limited.Select(r => r.UserId!.Value).Order());

        // The right password over the limit changed nothing, and no row says it did.
        Assert.DoesNotContain(await SecurityLogRows.WithUserAgentAsync(postgres.ConnectionString, userAgent), r => r.Event == "PasswordChanged");
        Assert.Equal(HttpStatusCode.OK, await SignInStatusAsync(_client, _data.OrgAdminA, AuthTestData.Password));
    }

    [Fact]
    public async Task WhenTheFirstRateLimitRowCannotBeSavedTheNextRefusalIsRecorded()
    {
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        var userAgent = SecurityLogRows.NewUserAgent();
        for (var i = 0; i < ChangePasswordRateLimiter.PerAccount; i++)
        {
            await ChangeAsync(token, Body(newPassword: "short"), userAgent);
        }

        _failingInsert.Armed = true;
        Assert.Equal(StatusCodes.Status500InternalServerError, (await ChangeAsync(token, Body(), userAgent)).Status);
        _failingInsert.Armed = false;
        Assert.Equal(StatusCodes.Status429TooManyRequests, (await ChangeAsync(token, Body(), userAgent)).Status);
        Assert.Equal(StatusCodes.Status429TooManyRequests, (await ChangeAsync(token, Body(), userAgent)).Status);

        Assert.Single(await SecurityLogRows.WithUserAgentAsync(postgres.ConnectionString, userAgent), r => r.Reason == "RateLimited");
    }

    [Fact]
    public async Task TheSuperAdminsRefusalsByTheRequestChecksAndTheRateLimitAreInThePlatformLog()
    {
        var token = await AuthTestData.SignInAsync(_client, _data.SuperAdmin);
        var userAgent = SecurityLogRows.NewUserAgent();
        for (var i = 0; i < ChangePasswordRateLimiter.PerAccount; i++)
        {
            Assert.Equal(StatusCodes.Status400BadRequest, (await ChangeAsync(token, Body(newPassword: "short"), userAgent)).Status);
        }

        Assert.Equal(StatusCodes.Status429TooManyRequests, (await ChangeAsync(token, Body(), userAgent)).Status);

        var rows = await SecurityLogRows.WithUserAgentAsync(postgres.ConnectionString, userAgent);
        Assert.Equal([.. Enumerable.Repeat("InvalidRequest", ChangePasswordRateLimiter.PerAccount), "RateLimited"], rows.Select(r => r.Reason));
        Assert.All(rows, r => Assert.Equal(("platform_security_log", (Guid?)null, _data.SuperAdmin.Id), (r.Table, r.TenantId, r.UserId)));
    }

    [Theory]
    [MemberData(nameof(SecurityLogSignInTests.HostileUserAgents), MemberType = typeof(SecurityLogSignInTests))]
    public async Task AHostileUserAgentIsStoredCleanedAndTheRightPasswordStillChanges(string sent, string? stored)
    {
        // A user agent that failed the INSERT would fail the change only for the right password, and so tell the
        // caller its guess was right.
        var token = await AuthTestData.SignInAsync(_client, _data.OrgUserA);

        var (status, _) = await ChangeAsync(token, Body(), sent);

        Assert.Equal(StatusCodes.Status204NoContent, status);
        var row = Assert.Single(await SecurityLogRows.OfUserAsync(postgres.ConnectionString, _data.OrgUserA.Id), r => r.Event == "PasswordChanged");
        Assert.Equal(stored, row.UserAgent);
        Assert.Equal(HttpStatusCode.OK, await SignInStatusAsync(_client, _data.OrgUserA, NewPassword));
    }

    [Fact]
    public async Task ThroughOurProxyTheForwardedClientIsStored()
    {
        var session = await RefreshCookie.SignInAsync(_client, _data.OrgAdminA);
        var changeAgent = SecurityLogRows.NewUserAgent();
        var logoutAgent = SecurityLogRows.NewUserAgent();

        await ChangeAsync(session.AccessToken, Body(currentPassword: _wrong), changeAgent, peer: OurProxy, forwardedFor: "198.51.100.23");
        await LogoutAsync(session.AccessToken, session.RefreshToken, logoutAgent, peer: OurProxy, forwardedFor: "198.51.100.24");

        Assert.Equal(IPAddress.Parse("198.51.100.23"), Assert.Single(await SecurityLogRows.WithUserAgentAsync(postgres.ConnectionString, changeAgent)).ClientIp);
        Assert.Equal(IPAddress.Parse("198.51.100.24"), Assert.Single(await SecurityLogRows.WithUserAgentAsync(postgres.ConnectionString, logoutAgent)).ClientIp);
    }

    [Fact]
    public async Task FromAnyOtherAddressTheConnectionsAddressIsStoredNotTheHeaders()
    {
        var session = await RefreshCookie.SignInAsync(_client, _data.OrgAdminA);
        var changeAgent = SecurityLogRows.NewUserAgent();
        var logoutAgent = SecurityLogRows.NewUserAgent();
        var peer = IPAddress.Parse("198.51.100.9");

        await ChangeAsync(session.AccessToken, Body(currentPassword: _wrong), changeAgent, peer: peer, forwardedFor: "203.0.113.66");
        await LogoutAsync(session.AccessToken, session.RefreshToken, logoutAgent, peer: peer, forwardedFor: "203.0.113.66");

        Assert.Equal(peer, Assert.Single(await SecurityLogRows.WithUserAgentAsync(postgres.ConnectionString, changeAgent)).ClientIp);
        Assert.Equal(peer, Assert.Single(await SecurityLogRows.WithUserAgentAsync(postgres.ConnectionString, logoutAgent)).ClientIp);
    }

    private Task<(int Status, string Body)> ChangeAsync(string accessToken, object body, string? userAgent, string? refreshToken = null, IPAddress? peer = null, string? forwardedFor = Client) =>
        PostAsync(_server, "/api/auth/change-password", JsonSerializer.Serialize(body, JsonSerializerOptions.Web), userAgent, peer, forwardedFor, accessToken, refreshToken);

    private Task<(int Status, string Body)> LogoutAsync(string accessToken, string? refreshToken, string? userAgent, IPAddress? peer = null, string? forwardedFor = Client) =>
        PostAsync(_server, "/api/auth/logout", "", userAgent, peer, forwardedFor, accessToken, refreshToken);
}
