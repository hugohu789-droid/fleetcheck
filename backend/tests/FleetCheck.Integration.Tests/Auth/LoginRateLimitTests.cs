using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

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

    public async Task InitializeAsync()
    {
        // A new factory per test, so each test starts with fresh limits.
        _factory = new ApiFactory(postgres.ConnectionString);
        _data = await AuthTestData.CreateAsync(_factory, postgres.ConnectionString);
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
        // Whole seconds until the one-minute window ends.
        Assert.True(int.TryParse(refused.RetryAfter, out var seconds), $"Retry-After was '{refused.RetryAfter}'");
        Assert.InRange(seconds, 1, 60);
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
        Assert.InRange(int.Parse(refused.RetryAfter!, System.Globalization.CultureInfo.InvariantCulture), 1, 60);
        // Another client is not affected.
        Assert.Equal(StatusCodes.Status200OK, (await LoginAsync(_clientB, _data.OrgAdminA.Email, AuthTestData.Password)).Status);
    }

    [Fact]
    public async Task InvalidRequestsCountTowardsTheIpLimit()
    {
        // Every attempt counts (SPEC FR-A1): a request the validator refuses is still an attempt. Each has its
        // own email (too long to be valid), so only the IP limit is reached.
        for (var i = 0; i < 30; i++)
        {
            Assert.Equal(StatusCodes.Status400BadRequest, (await LoginAsync(_clientA, $"{i}{new string('x', 260)}", "")).Status);
        }

        Assert.Equal(StatusCodes.Status429TooManyRequests, (await LoginAsync(_clientA, _data.OrgAdminA.Email, AuthTestData.Password)).Status);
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
    private async Task<(int Status, string? ContentType, string Body, string? RetryAfter)> LoginAsync(
        string client, string email, string password, IPAddress? peer = null)
    {
        var body = JsonSerializer.SerializeToUtf8Bytes(new { email, password }, JsonSerializerOptions.Web);
        var context = await _factory.Server.SendAsync(c =>
        {
            c.Connection.RemoteIpAddress = peer ?? _ourProxy;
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
