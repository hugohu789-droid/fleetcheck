using System.Net;
using System.Net.Http.Json;
using FleetCheck.Application.Auth;
using FleetCheck.Application.Common;
using FleetCheck.Domain.Users;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.Net.Http.Headers;
using Npgsql;

namespace FleetCheck.Integration.Tests.Auth;

/// <summary>
/// FR-A2 and FR-A3, SPEC 6.3: sign-in also sets a 7-day refresh token in an HttpOnly, Secure,
/// SameSite=Strict cookie for /api/auth; refresh rotates it; a rotated token used again revokes its whole
/// family; logout revokes it; a disabled account cannot refresh. Only a hash of each token is stored.
/// Absolute session lifetime (SPEC FR-A2): a family ends 30 days after its first sign-in, however often it
/// is refreshed; a refresh after that returns 401.
/// </summary>
public sealed class RefreshTokenTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
{
    // The clock starts now, not at a fixed date, because the bearer handler checks access tokens against
    // the real clock; only the refresh token's expiry is moved forward. It starts on a whole second, so the
    // expiry PostgreSQL stores (microseconds) is exactly the one computed, and the boundary tests are exact.
    private readonly FakeTimeProvider _clock = new(DateTimeOffset.FromUnixTimeSeconds(TimeProvider.System.GetUtcNow().ToUnixTimeSeconds()));
    private ApiFactory _factory = null!; // Set in InitializeAsync, which xUnit runs before each test.
    private HttpClient _client = null!; // As above.
    private AuthTestData _data = null!; // As above.

    public async Task InitializeAsync()
    {
        _factory = new ApiFactory(postgres.ConnectionString, services => services.AddSingleton<TimeProvider>(_clock));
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
    public async Task SignInSetsAHttpOnlySecureStrictCookieForAuthOnlyThatLastsSevenDays()
    {
        using var response = await _client.PostAsJsonAsync(new Uri("/api/auth/login", UriKind.Relative), new { email = _data.OrgAdminA.Email, password = AuthTestData.Password });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var cookie = RefreshCookie.From(response);
        Assert.NotNull(cookie);
        Assert.True(cookie.HttpOnly);
        Assert.True(cookie.Secure);
        Assert.Equal(SameSiteMode.Strict, cookie.SameSite);
        Assert.Equal("/api/auth", cookie.Path.ToString());
        Assert.Equal(_clock.GetUtcNow().AddDays(7).ToUnixTimeSeconds(), cookie.Expires?.ToUnixTimeSeconds());

        // 32 random bytes, base64url: long enough that it cannot be guessed.
        Assert.Equal(43, cookie.Value.Length);
    }

    [Fact]
    public async Task OnlyAHashOfTheTokenIsStored()
    {
        var session = await RefreshCookie.SignInAsync(_client, _data.OrgAdminA);

        var rows = await TokensOfAsync(_data.OrgAdminA);

        var row = Assert.Single(rows);
        Assert.Equal(RefreshCookie.Hash(session.RefreshToken), row.Hash);
        Assert.NotEqual(session.RefreshToken, row.Hash);
        Assert.Equal(_data.TenantA, row.TenantId);
        Assert.Null(row.RevokedAt);
    }

    [Fact]
    public async Task RefreshGivesAWorkingAccessTokenAndRotatesTheRefreshToken()
    {
        var session = await RefreshCookie.SignInAsync(_client, _data.OrgAdminA);

        using var response = await RefreshCookie.RefreshAsync(_client, session.RefreshToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore, "Cache-Control: no-store");
        var next = await RefreshCookie.SessionFromAsync(response);
        Assert.NotEqual(session.RefreshToken, next.RefreshToken);

        var token = new JsonWebToken(next.AccessToken);
        Assert.Equal(_data.OrgAdminA.Id.ToString(), token.Subject);
        Assert.Equal(_data.TenantA.ToString(), token.GetClaim(ClaimNames.TenantId).Value);
        Assert.Equal(
            _data.OrgAdminA.Permissions.Order(StringComparer.Ordinal),
            token.Claims.Where(c => c.Type == ClaimNames.Permission).Select(c => c.Value).Order(StringComparer.Ordinal));
        using var me = await AuthTestData.GetMeAsync(_client, next.AccessToken);
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);

        // The old token is revoked; the new one is in the same family.
        var rows = await TokensOfAsync(_data.OrgAdminA);
        var old = rows.Single(r => r.Hash == RefreshCookie.Hash(session.RefreshToken));
        var current = rows.Single(r => r.Hash == RefreshCookie.Hash(next.RefreshToken));
        Assert.NotNull(old.RevokedAt);
        Assert.Null(current.RevokedAt);
        Assert.Equal(old.FamilyId, current.FamilyId);
    }

    [Fact]
    public async Task UsingARotatedTokenAgainRevokesTheWholeFamilyButNotOtherSignIns()
    {
        var stolen = await RefreshCookie.SignInAsync(_client, _data.OrgAdminA);
        var otherDevice = await RefreshCookie.SignInAsync(_client, _data.OrgAdminA);
        using var rotated = await RefreshCookie.RefreshAsync(_client, stolen.RefreshToken);
        var current = await RefreshCookie.SessionFromAsync(rotated);

        using var reuse = await RefreshCookie.RefreshAsync(_client, stolen.RefreshToken);

        await AssertRefusedAsync(reuse);
        using var afterReuse = await RefreshCookie.RefreshAsync(_client, current.RefreshToken);
        await AssertRefusedAsync(afterReuse);
        using var other = await RefreshCookie.RefreshAsync(_client, otherDevice.RefreshToken);
        Assert.Equal(HttpStatusCode.OK, other.StatusCode);
    }

    [Fact]
    public async Task AtItsExpiryTheTokenIsRefusedAsExpiredNotAsReuse()
    {
        var session = await RefreshCookie.SignInAsync(_client, _data.OrgAdminA);

        _clock.Advance(TimeSpan.FromDays(7));
        using var response = await RefreshCookie.RefreshAsync(_client, session.RefreshToken);

        await AssertRefusedAsync(response);

        // Refused by the expiry check, not by a failed rotation: a failed rotation is treated as reuse and
        // would revoke the token.
        Assert.Null(Assert.Single(await TokensOfAsync(_data.OrgAdminA)).RevokedAt);
    }

    [Fact]
    public async Task OneMicrosecondBeforeExpiryTheTokenStillWorks()
    {
        var session = await RefreshCookie.SignInAsync(_client, _data.OrgAdminA);

        _clock.Advance(TimeSpan.FromDays(7) - TimeSpan.FromMicroseconds(1));
        using var response = await RefreshCookie.RefreshAsync(_client, session.RefreshToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public Task ASessionKeptAliveByRefreshingEndsThirtyDaysAfterSignIn() =>
        SessionEndsThirtyDaysAfterSignInAsync(_data.OrgAdminA);

    [Fact]
    public Task TheSuperAdminsSessionAlsoEndsThirtyDaysAfterSignIn() =>
        SessionEndsThirtyDaysAfterSignInAsync(_data.SuperAdmin);

    [Fact]
    public async Task OneMicrosecondBeforeTheSessionEndsRefreshStillWorksAndTheNewTokenExpiresWithTheSession()
    {
        var signedInAt = _clock.GetUtcNow();
        var session = await RefreshAliveUntilDay24Async(_data.OrgAdminA);

        _clock.SetUtcNow(signedInAt.AddDays(30) - TimeSpan.FromMicroseconds(1));
        using var response = await RefreshCookie.RefreshAsync(_client, session.RefreshToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(signedInAt.AddDays(30), RefreshCookie.From(response)?.Expires);
    }

    [Fact]
    public async Task ARotatedTokenStoredWithoutAFamilyStartStillCountsFromTheSignIn()
    {
        // The previous version rotated the token during the deploy that added family_started_at, so the token
        // has none, though its family's sign-in token does (the migration filled it). Its own issue time (day 6)
        // is not the family's start; the sign-in (day 0) is.
        var signedInAt = _clock.GetUtcNow();
        var session = await RefreshCookie.SignInAsync(_client, _data.OrgAdminA);
        _clock.SetUtcNow(signedInAt.AddDays(6));
        using var rotated = await RefreshCookie.RefreshAsync(_client, session.RefreshToken);
        var day6 = await RefreshCookie.SessionFromAsync(rotated);
        await ClearFamilyStartAsync("token_hash = @hash", RefreshCookie.Hash(day6.RefreshToken));

        _clock.SetUtcNow(signedInAt.AddDays(12));
        using var response = await RefreshCookie.RefreshAsync(_client, day6.RefreshToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var next = await RefreshCookie.SessionFromAsync(response);
        var row = (await TokensOfAsync(_data.OrgAdminA)).Single(r => r.Hash == RefreshCookie.Hash(next.RefreshToken));
        Assert.Equal(signedInAt, row.FamilyStartedAt);
    }

    [Fact]
    public async Task AFamilyWithNoStoredStartCountsFromItsFirstTokensCreation()
    {
        // Every token of the family lacks a start (the whole family began during that deploy): the first
        // token's creation time is the sign-in, the same rule the migration used.
        var signedInAt = _clock.GetUtcNow();
        var session = await RefreshCookie.SignInAsync(_client, _data.SuperAdmin);
        _clock.SetUtcNow(signedInAt.AddDays(6));
        using var rotated = await RefreshCookie.RefreshAsync(_client, session.RefreshToken);
        var day6 = await RefreshCookie.SessionFromAsync(rotated);
        await ClearFamilyStartAsync("platform_user_id = @user", _data.SuperAdmin.Id, table: "platform_refresh_token");

        _clock.SetUtcNow(signedInAt.AddDays(12));
        using var response = await RefreshCookie.RefreshAsync(_client, day6.RefreshToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var next = await RefreshCookie.SessionFromAsync(response);
        var row = (await TokensOfAsync(_data.SuperAdmin)).Single(r => r.Hash == RefreshCookie.Hash(next.RefreshToken));
        Assert.Equal(signedInAt, row.FamilyStartedAt);
    }

    [Fact]
    public async Task AFamilyStartAheadOfThisClockIsTakenAsNow()
    {
        // With more than one replica, the replica that issued the token may have a clock slightly ahead of
        // this one, so the stored start can be later than now. The successor's start is now instead, rather
        // than a token that starts after it was issued, which Domain refuses.
        var now = _clock.GetUtcNow();
        var session = await RefreshCookie.SignInAsync(_client, _data.OrgAdminA);
        await using (var connection = new NpgsqlConnection(postgres.ConnectionString))
        {
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand("UPDATE refresh_token SET family_started_at = @ahead WHERE token_hash = @hash", connection);
            command.Parameters.AddWithValue("ahead", now.AddSeconds(1));
            command.Parameters.AddWithValue("hash", RefreshCookie.Hash(session.RefreshToken));
            Assert.Equal(1, await command.ExecuteNonQueryAsync());
        }

        using var response = await RefreshCookie.RefreshAsync(_client, session.RefreshToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var next = await RefreshCookie.SessionFromAsync(response);
        var row = (await TokensOfAsync(_data.OrgAdminA)).Single(r => r.Hash == RefreshCookie.Hash(next.RefreshToken));
        Assert.Equal(now, row.FamilyStartedAt);
    }

    [Fact]
    public Task ATokenWhoseExpiryPassesTheSessionEndIsRefusedAfterDay30() =>
        UncappedTokenIsRefusedAfterTheSessionEndsAsync(clearFamilyStart: false);

    [Fact]
    public Task ATokenWithNoFamilyStartWhoseExpiryPassesTheSessionEndIsRefusedAfterDay30() =>
        UncappedTokenIsRefusedAfterTheSessionEndsAsync(clearFamilyStart: true);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-token-the-api-issued-0123456789abcdef")]
    public async Task NoCookieOrAnUnknownTokenIsRefused(string? refreshToken)
    {
        using var response = await RefreshCookie.RefreshAsync(_client, refreshToken);

        await AssertRefusedAsync(response);
    }

    [Fact]
    public async Task ADisabledAccountCannotRefreshAndLosesEveryRefreshToken()
    {
        var first = await RefreshCookie.SignInAsync(_client, _data.OrgUserA);
        await RefreshCookie.SignInAsync(_client, _data.OrgUserA);
        var colleague = await RefreshCookie.SignInAsync(_client, _data.OrgAdminA);
        await AuthTestData.DisableAsync(postgres.ConnectionString, _data.OrgUserA);

        using var response = await RefreshCookie.RefreshAsync(_client, first.RefreshToken);

        await AssertRefusedAsync(response);
        var rows = await TokensOfAsync(_data.OrgUserA);
        Assert.Equal(2, rows.Count);
        Assert.All(rows, r => Assert.NotNull(r.RevokedAt));

        // Only the disabled user's tokens: a colleague in the same organisation keeps their session.
        Assert.All(await TokensOfAsync(_data.OrgAdminA), r => Assert.Null(r.RevokedAt));
        using var other = await RefreshCookie.RefreshAsync(_client, colleague.RefreshToken);
        Assert.Equal(HttpStatusCode.OK, other.StatusCode);
    }

    [Fact]
    public async Task TheSuperAdminCanRefreshAndLogOut()
    {
        var session = await RefreshCookie.SignInAsync(_client, _data.SuperAdmin);

        using var refreshed = await RefreshCookie.RefreshAsync(_client, session.RefreshToken);
        Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);
        var next = await RefreshCookie.SessionFromAsync(refreshed);
        Assert.False(new JsonWebToken(next.AccessToken).TryGetClaim(ClaimNames.TenantId, out _));

        using var logout = await RefreshCookie.LogoutAsync(_client, next.AccessToken, next.RefreshToken);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        using var after = await RefreshCookie.RefreshAsync(_client, next.RefreshToken);
        await AssertRefusedAsync(after);
    }

    [Fact]
    public async Task UsingTheSuperAdminsRotatedTokenAgainRevokesTheirWholeFamilyButNotOtherSignIns()
    {
        // The platform_refresh_token branch of reuse detection, which is a separate query.
        var stolen = await RefreshCookie.SignInAsync(_client, _data.SuperAdmin);
        var otherDevice = await RefreshCookie.SignInAsync(_client, _data.SuperAdmin);
        using var rotated = await RefreshCookie.RefreshAsync(_client, stolen.RefreshToken);
        var current = await RefreshCookie.SessionFromAsync(rotated);

        using var reuse = await RefreshCookie.RefreshAsync(_client, stolen.RefreshToken);

        await AssertRefusedAsync(reuse);
        var rows = await TokensOfAsync(_data.SuperAdmin);
        Assert.Equal(3, rows.Count);
        Assert.NotNull(rows.Single(r => r.Hash == RefreshCookie.Hash(current.RefreshToken)).RevokedAt);
        Assert.Null(rows.Single(r => r.Hash == RefreshCookie.Hash(otherDevice.RefreshToken)).RevokedAt);
    }

    [Fact]
    public async Task ADisabledSuperAdminCannotRefreshAndLosesEveryRefreshToken()
    {
        // The platform_refresh_token branch of revoking all of an account's tokens.
        var first = await RefreshCookie.SignInAsync(_client, _data.SuperAdmin);
        await RefreshCookie.SignInAsync(_client, _data.SuperAdmin);
        var otherSuperAdmin = await RefreshCookie.SignInAsync(_client, _data.OtherSuperAdmin);
        await AuthTestData.DisableAsync(postgres.ConnectionString, _data.SuperAdmin);

        using var response = await RefreshCookie.RefreshAsync(_client, first.RefreshToken);

        await AssertRefusedAsync(response);
        var rows = await TokensOfAsync(_data.SuperAdmin);
        Assert.Equal(2, rows.Count);
        Assert.All(rows, r => Assert.NotNull(r.RevokedAt));

        // Only the disabled Super Admin's tokens: another platform user keeps their session.
        Assert.All(await TokensOfAsync(_data.OtherSuperAdmin), r => Assert.Null(r.RevokedAt));
        using var other = await RefreshCookie.RefreshAsync(_client, otherSuperAdmin.RefreshToken);
        Assert.Equal(HttpStatusCode.OK, other.StatusCode);
    }

    [Fact]
    public async Task LogoutRevokesTheTokenAndClearsTheCookie()
    {
        var session = await RefreshCookie.SignInAsync(_client, _data.OrgAdminA);

        using var logout = await RefreshCookie.LogoutAsync(_client, session.AccessToken, session.RefreshToken);

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        var cleared = RefreshCookie.From(logout);
        Assert.NotNull(cleared);
        Assert.Equal("/api/auth", cleared.Path.ToString());
        Assert.True(cleared.Expires < _clock.GetUtcNow());
        using var after = await RefreshCookie.RefreshAsync(_client, session.RefreshToken);
        await AssertRefusedAsync(after);
    }

    [Fact]
    public Task LogoutRevokesOnlyThePresentedTokenOfAnOrganisationUserSignedInTwice() =>
        LogoutRevokesOnlyThePresentedTokenAsync(_data.OrgAdminA);

    [Fact]
    public Task LogoutRevokesOnlyThePresentedTokenOfTheSuperAdminSignedInTwice() =>
        LogoutRevokesOnlyThePresentedTokenAsync(_data.SuperAdmin);

    [Fact]
    public async Task LogoutNeedsAnAccessToken()
    {
        var session = await RefreshCookie.SignInAsync(_client, _data.OrgAdminA);

        using var logout = await RefreshCookie.LogoutAsync(_client, accessToken: null, session.RefreshToken);

        Assert.Equal(HttpStatusCode.Unauthorized, logout.StatusCode);
        using var refresh = await RefreshCookie.RefreshAsync(_client, session.RefreshToken);
        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
    }

    [Fact]
    public async Task LogoutWithoutACookieStillSucceeds()
    {
        var session = await RefreshCookie.SignInAsync(_client, _data.OrgAdminA);

        using var logout = await RefreshCookie.LogoutAsync(_client, session.AccessToken, refreshToken: null);

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
    }

    [Fact]
    public async Task OfSeveralRotationsOfOneTokenAtOnceExactlyOneSucceeds()
    {
        // Two tabs refreshing at the same moment with the same cookie: one may rotate the token, the
        // others must not, whichever way the requests interleave (revoked check, or the row version when
        // both loaded it before either saved).
        var session = await RefreshCookie.SignInAsync(_client, _data.OrgAdminA);
        RefreshTokenMatch token;
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            token = await scope.ServiceProvider.GetRequiredService<IRefreshTokens>().FindAsync(session.RefreshToken, CancellationToken.None)
                ?? throw new InvalidOperationException("Token not found.");
        }

        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(async _ =>
        {
            await using var scope = _factory.Services.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<IRefreshTokens>().RotateAsync(token, CancellationToken.None);
        }));

        Assert.Single(results, r => r is RotationResult.Rotated);
    }

    [Fact]
    public async Task WhenTwoRefreshesLoadTheTokenBeforeEitherSavesTheSecondSaveFails()
    {
        // The interleaving the concurrent test above cannot force: both requests read the token while it is
        // still unrevoked. The xmin row version on refresh_token makes the second UPDATE match no row, so
        // RefreshTokens.RotateAsync gets a concurrency error and the refresh is treated as reuse.
        var session = await RefreshCookie.SignInAsync(_client, _data.OrgAdminA);
        var hash = RefreshCookie.Hash(session.RefreshToken);
        using var _ = TenantScope.For(_data.TenantA);
        await using var first = _factory.Services.CreateAsyncScope();
        await using var second = _factory.Services.CreateAsyncScope();
        var firstDb = first.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
        var secondDb = second.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
        var firstCopy = await firstDb.Set<RefreshToken>().SingleAsync(t => t.TokenHash == hash);
        var secondCopy = await secondDb.Set<RefreshToken>().SingleAsync(t => t.TokenHash == hash);

        firstCopy.Revoke(_clock.GetUtcNow());
        await firstDb.SaveChangesAsync();
        secondCopy.Revoke(_clock.GetUtcNow());

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => secondDb.SaveChangesAsync());
    }

    [Fact]
    public async Task ARotationWhoseRowChangesBeforeItSavesIsLost()
    {
        // RotateAsync's own catch: another request changes the row (and so its xmin) after RotateAsync loaded
        // it and before it saves. The interceptor makes that happen every time, from a separate connection.
        var interceptor = new ChangesTheTokenRowBeforeTheSave(postgres.ConnectionString);
        await using var factory = new ApiFactory(postgres.ConnectionString, services =>
            services.ConfigureDbContext<FleetCheckDbContext>(options => options.AddInterceptors(interceptor)));
        using var client = factory.CreateClient(RefreshCookie.NoCookieJar);
        var session = await RefreshCookie.SignInAsync(client, _data.OrgAdminA);
        await using var scope = factory.Services.CreateAsyncScope();
        var refreshTokens = scope.ServiceProvider.GetRequiredService<IRefreshTokens>();
        var token = await refreshTokens.FindAsync(session.RefreshToken, CancellationToken.None) ?? throw new InvalidOperationException("Token not found.");

        interceptor.Armed = true;
        var next = await refreshTokens.RotateAsync(token, CancellationToken.None);

        Assert.True(interceptor.Fired);
        Assert.IsType<RotationResult.Lost>(next);
        var row = Assert.Single(await TokensOfAsync(_data.OrgAdminA));
        Assert.Null(row.RevokedAt);
    }

    [Fact]
    public async Task AReuseThatRacesARotationStillRevokesTheWholeFamily()
    {
        // The thief rotates the stolen family while the user's reuse of an old token is revoking it: the
        // rotation commits after RevokeFamilyAsync loaded the family and before it saves, so the save
        // conflicts and the rotation's new successor was not in the first load. Every row must still end up
        // revoked, and the reuse must get the ordinary 401, not a 500.
        var interceptor = new RotatesBeforeTheSave();
        await using var factory = new ApiFactory(postgres.ConnectionString, services =>
            services.ConfigureDbContext<FleetCheckDbContext>(options => options.AddInterceptors(interceptor)));
        using var client = factory.CreateClient(RefreshCookie.NoCookieJar);
        var stolen = await RefreshCookie.SignInAsync(client, _data.OrgAdminA);
        using var rotated = await RefreshCookie.RefreshAsync(client, stolen.RefreshToken);
        var thief = await RefreshCookie.SessionFromAsync(rotated);
        interceptor.Rotate = async () =>
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var refreshTokens = scope.ServiceProvider.GetRequiredService<IRefreshTokens>();
            var token = await refreshTokens.FindAsync(thief.RefreshToken, CancellationToken.None) ?? throw new InvalidOperationException("Token not found.");
            Assert.IsType<RotationResult.Rotated>(await refreshTokens.RotateAsync(token, CancellationToken.None));
        };

        using var reuse = await RefreshCookie.RefreshAsync(client, stolen.RefreshToken);

        Assert.True(interceptor.Fired);
        await AssertRefusedAsync(reuse);
        var rows = await TokensOfAsync(_data.OrgAdminA);
        Assert.Equal(3, rows.Count);
        Assert.All(rows, r => Assert.NotNull(r.RevokedAt));
    }

    [Fact]
    public async Task ARefreshThatLosesTheRotationRaceIsRefusedAndEndsTheFamily()
    {
        await using var factory = new ApiFactory(postgres.ConnectionString, services =>
        {
            var real = services.Single(d => d.ServiceType == typeof(IRefreshTokens));
            services.Replace(ServiceDescriptor.Scoped<IRefreshTokens>(sp =>
                new LosesRotationRace((IRefreshTokens)ActivatorUtilities.CreateInstance(sp, real.ImplementationType!)))); // Registered by type (AddScoped<IRefreshTokens, RefreshTokens>), so it has one.
        });
        using var client = factory.CreateClient(RefreshCookie.NoCookieJar);
        var session = await RefreshCookie.SignInAsync(client, _data.OrgAdminA);

        using var response = await RefreshCookie.RefreshAsync(client, session.RefreshToken);

        await AssertRefusedAsync(response);
        Assert.All(await TokensOfAsync(_data.OrgAdminA), r => Assert.NotNull(r.RevokedAt));
    }

    // The same user on two devices: logout with one device's cookie ends that sign-in only. With one token
    // per user, a query on the user alone would find the same row, so the hash condition needs two.
    private async Task LogoutRevokesOnlyThePresentedTokenAsync(TestAccount account)
    {
        var laptop = await RefreshCookie.SignInAsync(_client, account);
        var phone = await RefreshCookie.SignInAsync(_client, account);

        using var logout = await RefreshCookie.LogoutAsync(_client, laptop.AccessToken, laptop.RefreshToken);

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        var rows = await TokensOfAsync(account);
        Assert.NotNull(rows.Single(r => r.Hash == RefreshCookie.Hash(laptop.RefreshToken)).RevokedAt);
        Assert.Null(rows.Single(r => r.Hash == RefreshCookie.Hash(phone.RefreshToken)).RevokedAt);
        using var afterLaptop = await RefreshCookie.RefreshAsync(_client, laptop.RefreshToken);
        await AssertRefusedAsync(afterLaptop);
        using var afterPhone = await RefreshCookie.RefreshAsync(_client, phone.RefreshToken);
        Assert.Equal(HttpStatusCode.OK, afterPhone.StatusCode);
    }

    // Signs in on day 0 and refreshes on days 6, 12, 18 and 24, each before the 7-day token expires. Every
    // token carries the sign-in time as its family start. Returns the session from day 24.
    private async Task<Session> RefreshAliveUntilDay24Async(TestAccount account)
    {
        var signedInAt = _clock.GetUtcNow();
        var session = await RefreshCookie.SignInAsync(_client, account);
        foreach (var day in new[] { 6, 12, 18, 24 })
        {
            _clock.SetUtcNow(signedInAt.AddDays(day));
            using var refreshed = await RefreshCookie.RefreshAsync(_client, session.RefreshToken);
            Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);
            session = await RefreshCookie.SessionFromAsync(refreshed);
        }

        Assert.All(await TokensOfAsync(account), r => Assert.Equal(signedInAt, r.FamilyStartedAt));
        return session;
    }

    private async Task SessionEndsThirtyDaysAfterSignInAsync(TestAccount account)
    {
        var signedInAt = _clock.GetUtcNow();
        var session = await RefreshAliveUntilDay24Async(account);

        // The day-24 token would last until day 31, but the session ends on day 30: its expiry and its
        // cookie say so.
        var day24 = (await TokensOfAsync(account)).Single(r => r.Hash == RefreshCookie.Hash(session.RefreshToken));
        Assert.Equal(signedInAt.AddDays(30), day24.ExpiresAt);

        _clock.SetUtcNow(signedInAt.AddDays(30));
        using var response = await RefreshCookie.RefreshAsync(_client, session.RefreshToken);

        await AssertRefusedAsync(response);

        // Refused as ended, not rotated and not treated as reuse: no new token, and the last one is not revoked.
        var rows = await TokensOfAsync(account);
        Assert.Equal(5, rows.Count);
        Assert.Null(rows.Single(r => r.Hash == RefreshCookie.Hash(session.RefreshToken)).RevokedAt);
    }

    // A token written by the previous version (before the migration, or during the deploy) has a plain
    // 7-day expiry, not capped at the session end: the day-24 token here is given day 31, as that version
    // would have. On day 30 and a half its own expiry has not passed, but the session has: 401, no
    // rotation, nothing revoked.
    private async Task UncappedTokenIsRefusedAfterTheSessionEndsAsync(bool clearFamilyStart)
    {
        var signedInAt = _clock.GetUtcNow();
        var session = await RefreshAliveUntilDay24Async(_data.OrgAdminA);
        var hash = RefreshCookie.Hash(session.RefreshToken);
        await using (var connection = new NpgsqlConnection(postgres.ConnectionString))
        {
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand("UPDATE refresh_token SET expires_at = @expires WHERE token_hash = @hash", connection);
            command.Parameters.AddWithValue("expires", signedInAt.AddDays(31));
            command.Parameters.AddWithValue("hash", hash);
            Assert.Equal(1, await command.ExecuteNonQueryAsync());
        }

        if (clearFamilyStart)
        {
            await ClearFamilyStartAsync("app_user_id = @user", _data.OrgAdminA.Id);
        }

        _clock.SetUtcNow(signedInAt.AddDays(30.5));
        using var response = await RefreshCookie.RefreshAsync(_client, session.RefreshToken);

        await AssertRefusedAsync(response);
        var rows = await TokensOfAsync(_data.OrgAdminA);
        Assert.Equal(5, rows.Count);
        Assert.Null(rows.Single(r => r.Hash == hash).RevokedAt);
    }

    // Sets family_started_at to NULL on the matching rows, as the previous version would have left them.
    private async Task ClearFamilyStartAsync(string where, object value, string table = "refresh_token")
    {
        await using var connection = new NpgsqlConnection(postgres.ConnectionString);
        await connection.OpenAsync();
        var parameter = where.Contains("@hash", StringComparison.Ordinal) ? "hash" : "user";
        await using var command = new NpgsqlCommand($"UPDATE {table} SET family_started_at = NULL WHERE {where}", connection);
        command.Parameters.AddWithValue(parameter, value);
        Assert.True(await command.ExecuteNonQueryAsync() > 0);
    }

    private static async Task AssertRefusedAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Contains(AuthenticationFailedException.SessionInvalid, await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        // No new token: the next sign-in replaces the dead cookie.
        Assert.Null(RefreshCookie.From(response));
    }

    private async Task<List<TokenRow>> TokensOfAsync(TestAccount account)
    {
        var (table, column) = account.TenantId is null ? ("platform_refresh_token", "platform_user_id") : ("refresh_token", "app_user_id");
        var tenant = account.TenantId is null ? "null::uuid" : "tenant_id";
        await using var connection = new NpgsqlConnection(postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            $"SELECT token_hash, family_id, revoked_at, {tenant}, family_started_at, expires_at FROM {table} WHERE {column} = @user", connection);
        command.Parameters.AddWithValue("user", account.Id);
        await using var reader = await command.ExecuteReaderAsync();
        var rows = new List<TokenRow>();
        while (await reader.ReadAsync())
        {
            rows.Add(new TokenRow(
                reader.GetString(0),
                reader.GetGuid(1),
                reader.IsDBNull(2) ? null : reader.GetFieldValue<DateTimeOffset>(2),
                reader.IsDBNull(3) ? null : reader.GetGuid(3),
                reader.IsDBNull(4) ? null : reader.GetFieldValue<DateTimeOffset>(4),
                reader.GetFieldValue<DateTimeOffset>(5)));
        }

        return rows;
    }

    private sealed record TokenRow(string Hash, Guid FamilyId, DateTimeOffset? RevokedAt, Guid? TenantId, DateTimeOffset? FamilyStartedAt, DateTimeOffset ExpiresAt);

    // The real store, except that every rotation reports that another request rotated the token first.
    private sealed class LosesRotationRace(IRefreshTokens inner) : IRefreshTokens
    {
        public Task<IssuedRefreshToken?> IssueForSignInAsync(Guid userId, Guid? tenantId, string verifiedPasswordHash, CancellationToken cancellationToken) =>
            inner.IssueForSignInAsync(userId, tenantId, verifiedPasswordHash, cancellationToken);

        public Task<RefreshTokenMatch?> FindAsync(string value, CancellationToken cancellationToken) => inner.FindAsync(value, cancellationToken);

        public Task<RotationResult> RotateAsync(RefreshTokenMatch token, CancellationToken cancellationToken) => Task.FromResult<RotationResult>(new RotationResult.Lost());

        public Task RevokeFamilyAsync(RefreshTokenMatch token, CancellationToken cancellationToken) => inner.RevokeFamilyAsync(token, cancellationToken);

        public Task RevokeAllAsync(Guid userId, Guid? tenantId, CancellationToken cancellationToken) => inner.RevokeAllAsync(userId, tenantId, cancellationToken);

        public Task RevokeOwnAsync(string value, Guid userId, Guid? tenantId, CancellationToken cancellationToken) => inner.RevokeOwnAsync(value, userId, tenantId, cancellationToken);
    }

    // The first time a save is about to revoke refresh_token rows, runs Rotate to completion first, on its own
    // scope and connection, as a concurrent refresh committing in that moment would.
    private sealed class RotatesBeforeTheSave : SaveChangesInterceptor
    {
        public Func<Task>? Rotate { get; set; }

        public bool Fired { get; private set; }

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            var revoking = eventData.Context?.ChangeTracker.Entries<RefreshToken>()
                .Any(e => e.State == EntityState.Modified && e.Entity.RevokedAt is not null) == true;
            if (Rotate is { } rotate && !Fired && revoking)
            {
                // Set first: the rotation's own save passes through this interceptor too.
                Fired = true;
                await rotate();
            }

            return result;
        }
    }

    // Before a save that changes a refresh_token row, touches that row from another connection, as a second
    // refresh saving first would. PostgreSQL gives the row a new xmin, so the save that follows matches no row.
    private sealed class ChangesTheTokenRowBeforeTheSave(string connectionString) : SaveChangesInterceptor
    {
        public bool Armed { get; set; }

        public bool Fired { get; private set; }

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            var modified = eventData.Context?.ChangeTracker.Entries<RefreshToken>().FirstOrDefault(e => e.State == EntityState.Modified);
            if (Armed && !Fired && modified is not null)
            {
                Fired = true;
                await using var connection = new NpgsqlConnection(connectionString);
                await connection.OpenAsync(cancellationToken);
                await using var command = new NpgsqlCommand("UPDATE refresh_token SET updated_at = updated_at WHERE id = @id", connection);
                command.Parameters.AddWithValue("id", modified.Entity.Id);
                Assert.Equal(1, await command.ExecuteNonQueryAsync(cancellationToken));
            }

            return result;
        }
    }
}
