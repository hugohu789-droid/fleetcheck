using System.Diagnostics;
using System.Net;
using System.Text.Json;
using FleetCheck.Api.Auth;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using static FleetCheck.Integration.Tests.Auth.ChangePasswordCalls;

namespace FleetCheck.Integration.Tests.Auth;

/// <summary>
/// SPEC FR-A3, rate limit: at most 5 change-password attempts a minute per account, in fixed one-minute windows,
/// checked before every other check; every attempt counts, successful or not, a demo account's included. Over
/// the limit, 429 with problem details and a Retry-After header. Separate from the sign-in limit (FR-A1).
/// </summary>
public sealed class ChangePasswordRateLimitTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
{
    private const string _wrong = "Not-the-password-9";
    private ApiFactory _factory = null!; // Set in InitializeAsync, which xUnit runs before each test.
    private HttpClient _client = null!; // As above.
    private AuthTestData _data = null!; // As above.

    public async Task InitializeAsync()
    {
        // A new factory per test, so each test starts with fresh limits.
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
    public async Task TheSixthAttemptAMinuteIsRefusedWith429ProblemDetailsAndRetryAfter()
    {
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await ChangeAsync(_client, token, Body(currentPassword: _wrong))).Status);
        }

        var refused = await ChangeAsync(_client, token, Body(currentPassword: _wrong));

        Assert.Equal(HttpStatusCode.TooManyRequests, refused.Status);
        Assert.Equal("application/problem+json", refused.ContentType);
        var problem = JsonSerializer.Deserialize<ProblemDetails>(refused.Body, JsonSerializerOptions.Web);
        Assert.NotNull(problem);
        Assert.Equal(429, problem.Status);
        Assert.False(string.IsNullOrWhiteSpace(problem.Title));
        // The built-in fixed-window limiter reports the window length, not the time left in it.
        Assert.Equal("60", refused.RetryAfter);
    }

    [Fact]
    public async Task OverTheLimitEvenTheRightCurrentPasswordIsRefusedAndNothingChanges()
    {
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        for (var i = 0; i < 5; i++)
        {
            await ChangeAsync(_client, token, Body(currentPassword: _wrong));
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await ChangeAsync(_client, token, Body())).Status);
        Assert.Equal(HttpStatusCode.OK, await SignInStatusAsync(_client, _data.OrgAdminA, AuthTestData.Password));
    }

    [Fact]
    public async Task SuccessfulAttemptsCountToo()
    {
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        var current = AuthTestData.Password;
        for (var i = 0; i < 5; i++)
        {
            var next = $"Changed-password-{i}";
            Assert.Equal(HttpStatusCode.NoContent, (await ChangeAsync(_client, token, Body(current, next))).Status);
            current = next;
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await ChangeAsync(_client, token, Body(current, "Changed-password-5"))).Status);
    }

    [Fact]
    public async Task RequestsRefusedByTheRequestChecksCount()
    {
        // The limit is checked before the request checks, so a request with no valid body still uses an attempt.
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await ChangeAsync(_client, token, Body(newPassword: "short"))).Status);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await ChangeAsync(_client, token, Body())).Status);
    }

    [Fact]
    public async Task ADemoAccountsAttemptsCount()
    {
        var demo = await AuthTestData.AddDemoAppUserAsync(_factory, _data.TenantA);
        var token = await AuthTestData.SignInAsync(_client, demo);
        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await ChangeAsync(_client, token, Body())).Status);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await ChangeAsync(_client, token, Body())).Status);
    }

    [Fact]
    public async Task TheSuperAdminsOwnAttemptsAreLimitedToo()
    {
        // A platform user has no organisation, so its attempts are counted under a key of its own kind
        // (ChangePasswordRateLimiter); the limit still applies.
        var token = await AuthTestData.SignInAsync(_client, _data.SuperAdmin);
        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await ChangeAsync(_client, token, Body(currentPassword: _wrong))).Status);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await ChangeAsync(_client, token, Body())).Status);
        Assert.Equal(HttpStatusCode.OK, await SignInStatusAsync(_client, _data.SuperAdmin, AuthTestData.Password));
    }

    [Fact]
    public async Task EachAccountHasItsOwnLimit()
    {
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        for (var i = 0; i < 5; i++)
        {
            await ChangeAsync(_client, token, Body(currentPassword: _wrong));
        }

        var colleague = await AuthTestData.SignInAsync(_client, _data.OrgUserA);
        var superAdmin = await AuthTestData.SignInAsync(_client, _data.SuperAdmin);

        Assert.Equal(HttpStatusCode.NoContent, (await ChangeAsync(_client, colleague, Body())).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await ChangeAsync(_client, superAdmin, Body())).Status);
    }

    [Fact]
    public async Task TheLimitIsPerAccountNotPerSession()
    {
        // A thief who signed in twice, or refreshed for new access tokens, still gets 5 attempts a minute in all.
        var first = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        var second = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        for (var i = 0; i < 5; i++)
        {
            await ChangeAsync(_client, first, Body(currentPassword: _wrong));
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await ChangeAsync(_client, second, Body())).Status);
    }

    [Fact]
    public async Task ChangeAttemptsDoNotCountTowardsTheSignInLimit()
    {
        // The change-password limit used up; then all ten sign-ins the sign-in limit allows (FR-A1) still succeed.
        // Were the six change attempts counted there, the sign-ins would be refused after four.
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        for (var i = 0; i < 5; i++)
        {
            await ChangeAsync(_client, token, Body(currentPassword: _wrong));
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await ChangeAsync(_client, token, Body(currentPassword: _wrong))).Status);
        for (var i = 0; i < 9; i++)
        {
            Assert.Equal(HttpStatusCode.OK, await SignInStatusAsync(_client, _data.OrgAdminA, AuthTestData.Password));
        }
    }

    [Fact]
    public async Task SignInsDoNotCountTowardsTheChangeLimit()
    {
        // The sign-in limit used up (ten, then 429); a change of password still succeeds. Were the sign-ins counted
        // towards the change limit of five, it would be refused.
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        for (var i = 0; i < 9; i++)
        {
            Assert.Equal(HttpStatusCode.OK, await SignInStatusAsync(_client, _data.OrgAdminA, AuthTestData.Password));
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, await SignInStatusAsync(_client, _data.OrgAdminA, AuthTestData.Password));
        Assert.Equal(HttpStatusCode.NoContent, (await ChangeAsync(_client, token, Body())).Status);
    }

    [Fact]
    public async Task WhenTheWindowEndsTheAttemptsAreAllowedAgain()
    {
        // Fixed windows. The built-in limiter takes no clock, so this API runs a two-second window; the one-minute
        // window itself is shown by Retry-After: 60 above. The attempts fail the request checks, so no hashing
        // slows them and they fit well inside the window.
        var window = TimeSpan.FromSeconds(2);
        await using var factory = _factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddSingleton(new ChangePasswordRateLimiter(window))));
        using var client = factory.CreateClient(RefreshCookie.NoCookieJar);
        var token = await AuthTestData.SignInAsync(client, _data.OrgAdminA);
        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await ChangeAsync(client, token, Body(newPassword: "short"))).Status);
        }

        var refused = await ChangeAsync(client, token, Body());
        Assert.Equal(HttpStatusCode.TooManyRequests, refused.Status);
        Assert.Equal("2", refused.RetryAfter);

        // Retried until the window has ended, for at most ten windows.
        var waited = Stopwatch.StartNew();
        HttpStatusCode status;
        do
        {
            await Task.Delay(window / 10);
            status = (await ChangeAsync(client, token, Body())).Status;
        }
        while (status == HttpStatusCode.TooManyRequests && waited.Elapsed < 10 * window);

        Assert.Equal(HttpStatusCode.NoContent, status);
    }
}
