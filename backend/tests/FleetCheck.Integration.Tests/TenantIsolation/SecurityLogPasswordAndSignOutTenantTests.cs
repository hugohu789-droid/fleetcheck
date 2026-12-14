using System.Text.Json;
using FleetCheck.Integration.Tests.Auth;
using FleetCheck.Integration.Tests.Logs;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using static FleetCheck.Integration.Tests.Auth.ChangePasswordCalls;
using static FleetCheck.Integration.Tests.Logs.SignInRequests;

namespace FleetCheck.Integration.Tests.TenantIsolation;

/// <summary>
/// SPEC 7.1 and FR-L2 for the security log at sign-out and password change: the row goes to the signed-in
/// account's own organisation, from its access token, whatever the request carries. The strongest forgery is
/// organisation A's user sending A's own valid token with B's live refresh cookie and B's IDs in the body and query.
/// </summary>
public sealed class SecurityLogPasswordAndSignOutTenantTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
{
    private ApiFactory _factory = null!; // Set in InitializeAsync, which xUnit runs before each test.
    private TestServer _server = null!; // As above.
    private HttpClient _client = null!; // As above.
    private AuthTestData _data = null!; // As above.

    public async Task InitializeAsync()
    {
        _factory = new ApiFactory(postgres.ConnectionString);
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
    public async Task ASignOutWithBsCookieIsRecordedOnlyInAsLogAndBsSessionStays()
    {
        var a = await RefreshCookie.SignInAsync(_client, _data.OrgAdminA);
        var b = await RefreshCookie.SignInAsync(_client, _data.OrgAdminB);
        var userAgent = SecurityLogRows.NewUserAgent();

        var (status, _) = await PostAsync(_server, $"/api/auth/logout?tenantId={_data.TenantB}&userId={_data.OrgAdminB.Id}", "", userAgent, accessToken: a.AccessToken, refreshToken: b.RefreshToken);

        Assert.Equal(StatusCodes.Status204NoContent, status);
        var row = Assert.Single(await SecurityLogRows.WithUserAgentAsync(postgres.ConnectionString, userAgent));
        Assert.Equal(("security_log", _data.TenantA, _data.OrgAdminA.Id, "SignedOut"), (row.Table, row.TenantId, row.UserId, row.Event));
        Assert.Equal(1, await UnrevokedTokensAsync(postgres.ConnectionString, _data.OrgAdminB));
    }

    [Theory]
    [InlineData(AuthTestData.Password, 204, "PasswordChanged", null)]
    [InlineData("Not-the-password-9", 400, "PasswordChangeRefused", "WrongCurrentPassword")]
    public async Task APasswordChangeWithBsCookieAndIdsIsRecordedOnlyInAsLog(string currentPassword, int expectedStatus, string expectedEvent, string? reason)
    {
        var a = await RefreshCookie.SignInAsync(_client, _data.OrgAdminA);
        var b = await RefreshCookie.SignInAsync(_client, _data.OrgAdminB);
        var userAgent = SecurityLogRows.NewUserAgent();
        var body = JsonSerializer.Serialize(new { currentPassword, newPassword = NewPassword, userId = _data.OrgAdminB.Id, tenantId = _data.TenantB }, JsonSerializerOptions.Web);

        var (status, _) = await PostAsync(_server, $"/api/auth/change-password?tenantId={_data.TenantB}&userId={_data.OrgAdminB.Id}", body, userAgent, accessToken: a.AccessToken, refreshToken: b.RefreshToken);

        Assert.Equal(expectedStatus, status);
        var row = Assert.Single(await SecurityLogRows.WithUserAgentAsync(postgres.ConnectionString, userAgent));
        Assert.Equal(("security_log", _data.TenantA, _data.OrgAdminA.Id), (row.Table, row.TenantId, row.UserId));
        Assert.Equal((expectedEvent, reason), (row.Event, row.Reason));
        Assert.Equal(1, await UnrevokedTokensAsync(postgres.ConnectionString, _data.OrgAdminB));
    }

    [Fact]
    public async Task AnUnsupportedContentTypeWithBsCookieAndIdsIsRecordedOnlyInAsLog()
    {
        var a = await RefreshCookie.SignInAsync(_client, _data.OrgAdminA);
        var b = await RefreshCookie.SignInAsync(_client, _data.OrgAdminB);
        var userAgent = SecurityLogRows.NewUserAgent();
        // With this content type the body is never read, so B's IDs in it show only that nothing is taken from it;
        // the query carries them too, and B's refresh cookie is sent.
        var body = JsonSerializer.Serialize(new { currentPassword = AuthTestData.Password, newPassword = NewPassword, userId = _data.OrgAdminB.Id, tenantId = _data.TenantB }, JsonSerializerOptions.Web);

        var (status, _) = await PostAsync(_server, $"/api/auth/change-password?tenantId={_data.TenantB}&userId={_data.OrgAdminB.Id}", body, userAgent, accessToken: a.AccessToken, refreshToken: b.RefreshToken, contentType: "text/plain");

        Assert.Equal(StatusCodes.Status415UnsupportedMediaType, status);
        var row = Assert.Single(await SecurityLogRows.WithUserAgentAsync(postgres.ConnectionString, userAgent));
        Assert.Equal(("security_log", _data.TenantA, _data.OrgAdminA.Id), (row.Table, row.TenantId, row.UserId));
        Assert.Equal(("PasswordChangeRefused", "InvalidRequest"), (row.Event, row.Reason));
        Assert.Equal(1, await UnrevokedTokensAsync(postgres.ConnectionString, _data.OrgAdminB));
    }

    [Fact]
    public async Task RefusalsByTheRequestChecksAndTheRateLimitAreRecordedOnlyInAsLog()
    {
        var a = await RefreshCookie.SignInAsync(_client, _data.OrgAdminA);
        var b = await RefreshCookie.SignInAsync(_client, _data.OrgAdminB);
        var userAgent = SecurityLogRows.NewUserAgent();
        var invalid = JsonSerializer.Serialize(new { userId = _data.OrgAdminB.Id, tenantId = _data.TenantB }, JsonSerializerOptions.Web);

        // Five refused by the validator use the account's five attempts; the sixth is over the limit.
        for (var i = 0; i < 6; i++)
        {
            await PostAsync(_server, $"/api/auth/change-password?tenantId={_data.TenantB}", invalid, userAgent, accessToken: a.AccessToken, refreshToken: b.RefreshToken);
        }

        var rows = await SecurityLogRows.WithUserAgentAsync(postgres.ConnectionString, userAgent);
        Assert.Equal(6, rows.Count);
        Assert.All(rows, r => Assert.Equal(("security_log", _data.TenantA, _data.OrgAdminA.Id), (r.Table, r.TenantId, r.UserId)));
        Assert.Equal(["InvalidRequest", "InvalidRequest", "InvalidRequest", "InvalidRequest", "InvalidRequest", "RateLimited"], rows.Select(r => r.Reason));

        // B's user has only the row of its own sign-in.
        Assert.Equal("SignInSucceeded", Assert.Single(await SecurityLogRows.OfUserAsync(postgres.ConnectionString, _data.OrgAdminB.Id)).Event);
    }
}
