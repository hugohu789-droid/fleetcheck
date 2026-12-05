using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FleetCheck.Api.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FleetCheck.Integration.Tests.Auth;

/// <summary>
/// SPEC FR-A1, rate limit: at most 10 sign-in attempts a minute per client IP and email, and 30 a minute per
/// client IP, in fixed one-minute windows; every attempt counts, successful or not. Over the limit the API
/// returns 429 with problem details and a Retry-After header. There is no limit per email alone. The client
/// IP is the one the forwarded-headers middleware settles on (ForwardedHeadersSetup).
/// </summary>
public sealed class LoginRateLimitTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
{
    // Requests arrive from our own proxy (a private address), which passes the client in X-Forwarded-For.
    private static readonly IPAddress _ourProxy = IPAddress.Parse("10.1.2.3");
    private const string _clientA = "203.0.113.10";
    private const string _clientB = "203.0.113.20";
    private ApiFactory _factory = null!; // Set in InitializeAsync, which xUnit runs before each test.
    private AuthTestData _data = null!; // As above.
    private TestServer _server = null!; // As above; the API every request goes to.

    public async Task InitializeAsync()
    {
        // A new factory per test, so each test starts with fresh limits.
        _factory = new ApiFactory(postgres.ConnectionString);
        _data = await AuthTestData.CreateAsync(_factory, postgres.ConnectionString);
        _server = _factory.Server;
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task TheEleventhAttemptAMinuteForOneIpAndEmailIsRefusedWith429ProblemDetailsAndRetryAfter()
    {
        for (var i = 0; i < 10; i++)
        {
            Assert.Equal(StatusCodes.Status401Unauthorized, (await LoginAsync(_clientA, _data.OrgAdminA.Email, "wrong")).Status);
        }

        var refused = await LoginAsync(_clientA, _data.OrgAdminA.Email, "wrong");

        Assert.Equal(StatusCodes.Status429TooManyRequests, refused.Status);
        Assert.Equal("application/problem+json", refused.ContentType);
        var problem = JsonSerializer.Deserialize<ProblemDetails>(refused.Body, JsonSerializerOptions.Web);
        Assert.NotNull(problem);
        Assert.Equal(StatusCodes.Status429TooManyRequests, problem.Status);
        Assert.False(string.IsNullOrWhiteSpace(problem.Title));
        // The built-in fixed-window limiter reports the window length, not the time left in it.
        Assert.Equal("60", refused.RetryAfter);
    }

    [Fact]
    public async Task SuccessfulAttemptsCountToo()
    {
        for (var i = 0; i < 10; i++)
        {
            Assert.Equal(StatusCodes.Status200OK, (await LoginAsync(_clientA, _data.OrgAdminA.Email, AuthTestData.Password)).Status);
        }

        Assert.Equal(StatusCodes.Status429TooManyRequests, (await LoginAsync(_clientA, _data.OrgAdminA.Email, AuthTestData.Password)).Status);
    }

    [Fact]
    public async Task OverTheLimitEvenTheRightPasswordIsRefused()
    {
        for (var i = 0; i < 10; i++)
        {
            await LoginAsync(_clientA, _data.OrgAdminA.Email, "wrong");
        }

        Assert.Equal(StatusCodes.Status429TooManyRequests, (await LoginAsync(_clientA, _data.OrgAdminA.Email, AuthTestData.Password)).Status);
    }

    [Fact]
    public async Task TheEmailIsComparedWithoutCaseOrSurroundingSpaces()
    {
        for (var i = 0; i < 10; i++)
        {
            await LoginAsync(_clientA, _data.OrgAdminA.Email, "wrong");
        }

        var refused = await LoginAsync(_clientA, $"  {_data.OrgAdminA.Email.ToUpperInvariant()} ", "wrong");

        Assert.Equal(StatusCodes.Status429TooManyRequests, refused.Status);
    }

    [Fact]
    public async Task AnotherEmailFromTheSameIpHasItsOwnTenAttempts()
    {
        for (var i = 0; i < 10; i++)
        {
            await LoginAsync(_clientA, _data.OrgAdminA.Email, "wrong");
        }

        Assert.Equal(StatusCodes.Status200OK, (await LoginAsync(_clientA, _data.OrgUserA.Email, AuthTestData.Password)).Status);
    }

    [Fact]
    public async Task TheSameEmailFromAnotherIpIsNotLimitedThereBecauseThereIsNoLimitPerEmailAlone()
    {
        // The demo accounts' emails are public: a limit per email would let anyone lock them out.
        for (var i = 0; i < 11; i++)
        {
            await LoginAsync(_clientA, _data.OrgAdminA.Email, "wrong");
        }

        Assert.Equal(StatusCodes.Status200OK, (await LoginAsync(_clientB, _data.OrgAdminA.Email, AuthTestData.Password)).Status);
    }

    [Fact]
    public async Task TheThirtyFirstAttemptAMinuteFromOneIpIsRefusedWhateverTheEmail()
    {
        // 30 attempts with 30 emails, so no IP-and-email limit is reached.
        for (var i = 0; i < 30; i++)
        {
            Assert.Equal(StatusCodes.Status401Unauthorized, (await LoginAsync(_clientA, $"nobody{i}@example.test", "wrong")).Status);
        }

        var refused = await LoginAsync(_clientA, _data.OrgAdminA.Email, AuthTestData.Password);

        Assert.Equal(StatusCodes.Status429TooManyRequests, refused.Status);
        Assert.Equal("60", refused.RetryAfter);
        // Another client is not affected.
        Assert.Equal(StatusCodes.Status200OK, (await LoginAsync(_clientB, _data.OrgAdminA.Email, AuthTestData.Password)).Status);
    }

    [Fact]
    public async Task InvalidRequestsCountTowardsTheIpLimit()
    {
        // Every attempt counts (SPEC FR-A1): a request the validator refuses (here, no password) is still an
        // attempt. Each has its own email, so only the IP limit is reached.
        for (var i = 0; i < 30; i++)
        {
            Assert.Equal(StatusCodes.Status400BadRequest, (await LoginAsync(_clientA, $"nobody{i}@example.test", "")).Status);
        }

        Assert.Equal(StatusCodes.Status429TooManyRequests, (await LoginAsync(_clientA, _data.OrgAdminA.Email, AuthTestData.Password)).Status);
    }

    [Fact]
    public async Task UnreadableBodiesCountTowardsTheIpLimit()
    {
        // A body that is not JSON binds no email; all such attempts share the empty email's 10, and count on
        // the IP, the refused eleventh included: these 11 and 19 ordinary attempts reach the IP's 30.
        for (var i = 0; i < 10; i++)
        {
            Assert.Equal(StatusCodes.Status400BadRequest, (await SendAsync(_clientA, "{not json", _ourProxy)).Status);
        }

        Assert.Equal(StatusCodes.Status429TooManyRequests, (await SendAsync(_clientA, "{not json", _ourProxy)).Status);
        for (var i = 0; i < 19; i++)
        {
            Assert.Equal(StatusCodes.Status401Unauthorized, (await LoginAsync(_clientA, $"nobody{i}@example.test", "wrong")).Status);
        }

        Assert.Equal(StatusCodes.Status429TooManyRequests, (await LoginAsync(_clientA, _data.OrgAdminA.Email, AuthTestData.Password)).Status);
    }

    [Fact]
    public async Task EmailsLongerThanAnyValidOneShareOneCounter()
    {
        // Each made-up over-long email would otherwise get its own counter and its own 10 attempts.
        for (var i = 0; i < 10; i++)
        {
            Assert.Equal(StatusCodes.Status400BadRequest, (await LoginAsync(_clientA, $"{i}{new string('x', 260)}", "")).Status);
        }

        Assert.Equal(StatusCodes.Status429TooManyRequests, (await LoginAsync(_clientA, $"other{new string('y', 260)}", "")).Status);
        // A valid email from the same IP still has its own 10.
        Assert.Equal(StatusCodes.Status200OK, (await LoginAsync(_clientA, _data.OrgAdminA.Email, AuthTestData.Password)).Status);
    }

    [Fact]
    public async Task AnIpv4ClientSeenAsIpv6IsTheSameClient()
    {
        // Kestrel may report an IPv4 peer in its IPv6-mapped form; both forms share one counter.
        for (var i = 0; i < 5; i++)
        {
            await LoginAsync("unused", _data.OrgAdminA.Email, "wrong", peer: IPAddress.Parse("198.51.100.9"));
            await LoginAsync("unused", _data.OrgAdminA.Email, "wrong", peer: IPAddress.Parse("::ffff:198.51.100.9"));
        }

        var refused = await LoginAsync("unused", _data.OrgAdminA.Email, "wrong", peer: IPAddress.Parse("198.51.100.9"));

        Assert.Equal(StatusCodes.Status429TooManyRequests, refused.Status);
    }

    [Fact]
    public async Task WhenTheWindowEndsTheAttemptsAreAllowedAgain()
    {
        // Fixed windows (SPEC FR-A1). The built-in limiter takes no clock, so this API runs a one-second
        // window; the one-minute window itself is shown by Retry-After: 60 in the tests above. The ten
        // attempts have no password, so they are refused before any hashing and fit well inside the window.
        var window = TimeSpan.FromSeconds(2);
        _server = _factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddSingleton(new LoginRateLimiter(window)))).Server;
        for (var i = 0; i < 10; i++)
        {
            Assert.Equal(StatusCodes.Status400BadRequest, (await LoginAsync(_clientA, _data.OrgAdminA.Email, "")).Status);
        }

        var refused = await LoginAsync(_clientA, _data.OrgAdminA.Email, AuthTestData.Password);
        Assert.Equal(StatusCodes.Status429TooManyRequests, refused.Status);
        Assert.Equal("2", refused.RetryAfter);

        // Retried until the window has ended, for at most ten windows.
        var waited = System.Diagnostics.Stopwatch.StartNew();
        int status;
        do
        {
            await Task.Delay(window / 10);
            status = (await LoginAsync(_clientA, _data.OrgAdminA.Email, AuthTestData.Password)).Status;
        }
        while (status == StatusCodes.Status429TooManyRequests && waited.Elapsed < 10 * window);

        Assert.Equal(StatusCodes.Status200OK, status);
    }

    [Fact]
    public async Task ACallerNotBehindOurProxyCannotDodgeTheLimitWithItsOwnForwardedFor()
    {
        // A caller from outside our network is limited on its own address, whatever X-Forwarded-For it sends.
        var outsider = IPAddress.Parse("198.51.100.9");
        for (var i = 0; i < 10; i++)
        {
            await LoginAsync($"203.0.113.{100 + i}", _data.OrgAdminA.Email, "wrong", peer: outsider);
        }

        var refused = await LoginAsync("203.0.113.200", _data.OrgAdminA.Email, "wrong", peer: outsider);

        Assert.Equal(StatusCodes.Status429TooManyRequests, refused.Status);
    }

    // Sends POST /api/auth/login as if from the given client through our proxy (or from `peer` directly).
    private Task<(int Status, string? ContentType, string Body, string? RetryAfter)> LoginAsync(
        string client, string email, string password, IPAddress? peer = null) =>
        SendAsync(client, JsonSerializer.Serialize(new { email, password }, JsonSerializerOptions.Web), peer ?? _ourProxy);

    private async Task<(int Status, string? ContentType, string Body, string? RetryAfter)> SendAsync(
        string client, string json, IPAddress peer)
    {
        var body = Encoding.UTF8.GetBytes(json);
        var context = await _server.SendAsync(c =>
        {
            c.Connection.RemoteIpAddress = peer;
            c.Request.Method = HttpMethods.Post;
            c.Request.Scheme = "http";
            c.Request.Path = "/api/auth/login";
            c.Request.Headers["X-Forwarded-For"] = client;
            c.Request.Headers["X-Forwarded-Proto"] = "https";
            c.Request.ContentType = "application/json";
            c.Request.Body = new MemoryStream(body);
        });

        using var reader = new StreamReader(context.Response.Body, Encoding.UTF8);
        var text = await reader.ReadToEndAsync();
        return (
            context.Response.StatusCode,
            context.Response.ContentType?.Split(';')[0],
            text,
            context.Response.Headers.RetryAfter.FirstOrDefault());
    }
}
