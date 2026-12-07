using System.Diagnostics;
using System.Net;
using System.Text.Json;
using FleetCheck.Api.Auth;
using FleetCheck.Integration.Tests.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using static FleetCheck.Integration.Tests.Logs.SignInRequests;

namespace FleetCheck.Integration.Tests.Logs;

/// <summary>
/// SPEC FR-L2, the sign-in refusals that never reach the Login use case: refused by the request checks, and over
/// the rate limit (FR-A1). Both go to <c>platform_security_log</c> with no user, and the rate limit adds at most one
/// row per key and window.
/// </summary>
public sealed class SecurityLogSignInFilterTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
{
    // Long enough that no test here crosses a window boundary by chance; the test across two windows sets its own.
    private static readonly TimeSpan _longWindow = TimeSpan.FromHours(1);

    private ApiFactory _factory = null!; // Set in InitializeAsync, which xUnit runs before each test.
    private TestServer _server = null!; // As above.
    private AuthTestData _data = null!; // As above.

    public async Task InitializeAsync()
    {
        _factory = WithWindow(_longWindow);
        _server = _factory.Server;
        _data = await AuthTestData.CreateAsync(_factory, postgres.ConnectionString);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task AValidatorFailureIsRecordedAsInvalidRequestWithNoUser()
    {
        var userAgent = SecurityLogRows.NewUserAgent();

        var (status, _) = await SendAsync(_server, JsonSerializer.Serialize(new { email = _data.OrgAdminA.Email }), userAgent);

        Assert.Equal(StatusCodes.Status400BadRequest, status);
        var row = Assert.Single(await SecurityLogRows.WithUserAgentAsync(postgres.ConnectionString, userAgent));
        Assert.Equal(("platform_security_log", (Guid?)null, "SignInRefused", "InvalidRequest"), (row.Table, row.UserId, row.Event, row.Reason));
        Assert.Equal(IPAddress.Parse(Client), row.ClientIp);
    }

    [Theory]
    [InlineData("{")]
    [InlineData("")]
    [InlineData("[]")]
    public async Task ABodyThatDoesNotBindIsRecordedAsInvalidRequest(string body)
    {
        // [ApiController]'s own 400, which comes before the validation filter.
        var userAgent = SecurityLogRows.NewUserAgent();

        var (status, _) = await SendAsync(_server, body, userAgent);

        Assert.Equal(StatusCodes.Status400BadRequest, status);
        var row = Assert.Single(await SecurityLogRows.WithUserAgentAsync(postgres.ConnectionString, userAgent));
        Assert.Equal(("platform_security_log", "InvalidRequest"), (row.Table, row.Reason));
    }

    [Theory]
    [InlineData("text/plain")]
    [InlineData(null)]
    public async Task AnUnsupportedContentTypeIsRecordedAsInvalidRequestWithNoUser(string? contentType)
    {
        // [ApiController]'s own 415, for a content type the API does not read (none included): the body is not read.
        var userAgent = SecurityLogRows.NewUserAgent();
        var body = JsonSerializer.Serialize(new { email = _data.OrgAdminA.Email, password = AuthTestData.Password }, JsonSerializerOptions.Web);

        var (status, _) = await SendAsync(_server, body, userAgent, contentType: contentType);

        Assert.Equal(StatusCodes.Status415UnsupportedMediaType, status);
        var row = Assert.Single(await SecurityLogRows.WithUserAgentAsync(postgres.ConnectionString, userAgent));
        Assert.Equal(("platform_security_log", (Guid?)null, (Guid?)null), (row.Table, row.TenantId, row.UserId));
        Assert.Equal(("SignInRefused", "InvalidRequest"), (row.Event, row.Reason));
        Assert.Equal(IPAddress.Parse(Client), row.ClientIp);
    }

    [Fact]
    public async Task AttemptsWithAnUnsupportedContentTypeAreCountedOnTheIpAndTheEmptyEmail()
    {
        // No body is read, so no email: the attempts share the IP's empty-email key (10) and count on the IP (30).
        var userAgent = SecurityLogRows.NewUserAgent();
        var body = JsonSerializer.Serialize(new { email = _data.OrgAdminA.Email, password = AuthTestData.Password }, JsonSerializerOptions.Web);
        for (var i = 0; i < LoginRateLimiter.PerIpAndEmail; i++)
        {
            Assert.Equal(StatusCodes.Status415UnsupportedMediaType, (await SendAsync(_server, body, userAgent, contentType: "text/plain")).Status);
        }

        // One InvalidRequest row per attempt: at most 10 a window from one IP's unread bodies.
        Assert.Equal(LoginRateLimiter.PerIpAndEmail, (await SecurityLogRows.WithUserAgentAsync(postgres.ConnectionString, userAgent)).Count(r => r.Reason == "InvalidRequest"));

        Assert.Equal(StatusCodes.Status429TooManyRequests, (await SendAsync(_server, body, userAgent, contentType: "text/plain")).Status);
        Assert.Single(await RateLimitedAsync(userAgent));

        // The refused eleventh still took an IP permit: 19 more with other emails reach the IP's 30.
        for (var i = LoginRateLimiter.PerIpAndEmail + 1; i < LoginRateLimiter.PerIp; i++)
        {
            Assert.Equal(StatusCodes.Status400BadRequest, (await NoPasswordAsync(_server, $"other-{i}@example.com", userAgent)).Status);
        }

        Assert.Equal(StatusCodes.Status429TooManyRequests, (await NoPasswordAsync(_server, "one-more@example.com", userAgent)).Status);
        Assert.Equal(2, (await RateLimitedAsync(userAgent)).Count); // The IP key's own first refusal.
    }

    [Fact]
    public async Task ARefusalByTheUseCaseAddsNoInvalidRequestRow()
    {
        var userAgent = SecurityLogRows.NewUserAgent();

        var (status, _) = await SignInAsync(_server, _data.OrgAdminA.Email, "Wrong-password-1", userAgent);

        Assert.Equal(StatusCodes.Status401Unauthorized, status);
        Assert.Equal("WrongPassword", Assert.Single(await SecurityLogRows.WithUserAgentAsync(postgres.ConnectionString, userAgent)).Reason);
    }

    [Fact]
    public async Task OverTheLimitForAnIpAndEmailOneRowIsRecordedWhateverTheNumberOfRefusals()
    {
        var userAgent = SecurityLogRows.NewUserAgent();
        var email = _data.OrgAdminA.Email;
        for (var i = 0; i < LoginRateLimiter.PerIpAndEmail; i++)
        {
            Assert.Equal(StatusCodes.Status400BadRequest, (await NoPasswordAsync(_server, email, userAgent)).Status);
        }

        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(StatusCodes.Status429TooManyRequests, (await NoPasswordAsync(_server, email, userAgent)).Status);
        }

        var limited = await RateLimitedAsync(userAgent);
        var row = Assert.Single(limited);
        Assert.Equal(("platform_security_log", (Guid?)null, "SignInRefused"), (row.Table, row.UserId, row.Event));
        Assert.Equal(IPAddress.Parse(Client), row.ClientIp);

        // The key held the email; no row does.
        var rows = await SecurityLogRows.WithUserAgentAsync(postgres.ConnectionString, userAgent);
        Assert.DoesNotContain(email, string.Join("|", rows.Select(r => r.ToString())), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task TheIpLimitAndTheIpAndEmailLimitEachRecordTheirOwnRow()
    {
        var userAgent = SecurityLogRows.NewUserAgent();
        var first = _data.OrgAdminA.Email;

        // Over the IP-and-email limit for the first email: its row. The refused attempt still took an IP permit.
        for (var i = 0; i <= LoginRateLimiter.PerIpAndEmail; i++)
        {
            await NoPasswordAsync(_server, first, userAgent);
        }

        Assert.Single(await RateLimitedAsync(userAgent));

        // The rest of the IP's 30 on other emails, then over the IP limit: a second row, for the IP's key.
        for (var i = LoginRateLimiter.PerIpAndEmail + 1; i < LoginRateLimiter.PerIp; i++)
        {
            Assert.Equal(StatusCodes.Status400BadRequest, (await NoPasswordAsync(_server, $"other-{i}@example.com", userAgent)).Status);
        }

        Assert.Equal(StatusCodes.Status429TooManyRequests, (await NoPasswordAsync(_server, "one-more@example.com", userAgent)).Status);
        Assert.Equal(2, (await RateLimitedAsync(userAgent)).Count);

        // More refusals of either key, in the same windows: no more rows.
        await NoPasswordAsync(_server, first, userAgent);
        await NoPasswordAsync(_server, "yet-another@example.com", userAgent);
        Assert.Equal(2, (await RateLimitedAsync(userAgent)).Count);
    }

    [Fact]
    public async Task RefusalsArrivingTogetherRecordOneRow()
    {
        // A flood is when refusals arrive at the same moment: only one of them may claim the window's row.
        var userAgent = SecurityLogRows.NewUserAgent();
        var email = _data.OrgAdminA.Email;
        for (var i = 0; i < LoginRateLimiter.PerIpAndEmail; i++)
        {
            await NoPasswordAsync(_server, email, userAgent);
        }

        var statuses = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => NoPasswordAsync(_server, email, userAgent)));

        Assert.All(statuses, s => Assert.Equal(StatusCodes.Status429TooManyRequests, s.Status));
        Assert.Single(await RateLimitedAsync(userAgent));
    }

    [Fact]
    public async Task EachWindowWithRefusalsGetsItsOwnRow()
    {
        // A short window, refused in two of them. Where the windows begin is the limiter's own business, so the test
        // does not assume it: it sends until refused, then waits until a request is allowed again (a new window),
        // then sends until refused again.
        await using var factory = WithWindow(TimeSpan.FromSeconds(2));
        var userAgent = SecurityLogRows.NewUserAgent();
        var email = _data.OrgAdminA.Email;

        await SendUntilRefusedAsync(factory.Server, email, userAgent);
        Assert.Single(await RateLimitedAsync(userAgent));

        await NoPasswordAsync(factory.Server, email, userAgent);
        Assert.Single(await RateLimitedAsync(userAgent));

        await WaitUntilAllowedAsync(factory.Server, email, userAgent);
        await SendUntilRefusedAsync(factory.Server, email, userAgent);
        Assert.Equal(2, (await RateLimitedAsync(userAgent)).Count);
    }

    private ApiFactory WithWindow(TimeSpan window) =>
        new(postgres.ConnectionString, services => services.AddSingleton(new LoginRateLimiter(window)));

    // A sign-in with a valid email and no password: refused by the validator, so it is fast (no password hash) and
    // still counted by the limiter on the IP and that email.
    private static Task<(int Status, string Body)> NoPasswordAsync(TestServer server, string email, string userAgent) =>
        SendAsync(server, JsonSerializer.Serialize(new { email }, JsonSerializerOptions.Web), userAgent);

    private async Task<List<SecurityLogRow>> RateLimitedAsync(string userAgent) =>
        [.. (await SecurityLogRows.WithUserAgentAsync(postgres.ConnectionString, userAgent)).Where(r => r.Reason == "RateLimited")];

    private static async Task SendUntilRefusedAsync(TestServer server, string email, string userAgent)
    {
        for (var i = 0; i <= LoginRateLimiter.PerIpAndEmail; i++)
        {
            if ((await NoPasswordAsync(server, email, userAgent)).Status == StatusCodes.Status429TooManyRequests)
            {
                return;
            }
        }

        Assert.Fail("No refusal after more attempts than the limit allows.");
    }

    // A retry until the limiter allows a request again, not a fixed sleep. Spaced out, so the tries stay well under
    // the IP's own limit of 30 a window and cannot be refused by that limit instead.
    private static async Task WaitUntilAllowedAsync(TestServer server, string email, string userAgent)
    {
        var waited = Stopwatch.StartNew();
        while ((await NoPasswordAsync(server, email, userAgent)).Status == StatusCodes.Status429TooManyRequests)
        {
            Assert.True(waited.Elapsed < TimeSpan.FromSeconds(30), "The limiter never allowed a request again.");
            await Task.Delay(TimeSpan.FromMilliseconds(300));
        }
    }
}
