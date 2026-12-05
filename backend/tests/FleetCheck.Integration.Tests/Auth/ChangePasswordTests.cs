using System.Data.Common;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text.Json;
using FleetCheck.Application.Auth;
using FleetCheck.Domain.Users;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using static FleetCheck.Integration.Tests.Auth.ChangePasswordCalls;

namespace FleetCheck.Integration.Tests.Auth;

/// <summary>
/// SPEC FR-A3, change password (<c>POST /api/auth/change-password</c>), for every signed-in account. Checks, in
/// this order: the request alone (current password given and at most 256 characters; new password 8 to 256
/// characters and different from the current one as sent), 400 with the fields named; a demo account, 403
/// (FR-A4); the current password, 400 with the field named. On success every other refresh-token family of the
/// account is revoked in the same transaction; the family of the refresh cookie sent stays only if the cookie is
/// a live token of the same account (not revoked, not expired, family within its 30-day session, FR-A2).
/// The rate limit is in ChangePasswordRateLimitTests.
/// </summary>
public sealed class ChangePasswordTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
{
    // As in RefreshTokenTests: the refresh token's expiry follows this clock, access tokens the real one.
    private readonly FakeTimeProvider _clock = new(DateTimeOffset.FromUnixTimeSeconds(TimeProvider.System.GetUtcNow().ToUnixTimeSeconds()));
    private ApiFactory _factory = null!; // Set in InitializeAsync, which xUnit runs before each test.
    private HttpClient _client = null!; // As above.
    private AuthTestData _data = null!; // As above.

    public async Task InitializeAsync()
    {
        // A new factory per test, so each test starts with fresh rate limits.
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
    public async Task AnOrganisationUserChangesTheirPasswordAndOnlyTheNewOneSignsIn()
    {
        var session = await RefreshCookie.SignInAsync(_client, _data.OrgUserA);

        var answer = await ChangeAsync(_client, session.AccessToken, Body(), session.RefreshToken);

        Assert.Equal(HttpStatusCode.NoContent, answer.Status);
        Assert.Equal(HttpStatusCode.Unauthorized, await SignInStatusAsync(_client, _data.OrgUserA, AuthTestData.Password));
        Assert.Equal(HttpStatusCode.OK, await SignInStatusAsync(_client, _data.OrgUserA, NewPassword));
    }

    [Fact]
    public async Task TheSuperAdminChangesTheirPasswordAndOnlyTheNewOneSignsIn()
    {
        var session = await RefreshCookie.SignInAsync(_client, _data.SuperAdmin);
        var other = await RefreshCookie.SignInAsync(_client, _data.SuperAdmin);

        var answer = await ChangeAsync(_client, session.AccessToken, Body(), session.RefreshToken);

        Assert.Equal(HttpStatusCode.NoContent, answer.Status);
        Assert.Equal(HttpStatusCode.Unauthorized, await SignInStatusAsync(_client, _data.SuperAdmin, AuthTestData.Password));
        Assert.Equal(HttpStatusCode.OK, await SignInStatusAsync(_client, _data.SuperAdmin, NewPassword));
        // platform_refresh_token: the other session is signed out, this one stays.
        Assert.Equal(HttpStatusCode.Unauthorized, await RefreshStatusAsync(_client, other.RefreshToken));
        Assert.Equal(HttpStatusCode.OK, await RefreshStatusAsync(_client, session.RefreshToken));
    }

    [Fact]
    public async Task EveryOtherSessionIsSignedOutAndTheOneThatMadeTheChangeStays()
    {
        var caller = await RefreshCookie.SignInAsync(_client, _data.OrgAdminA);
        var phone = await RefreshCookie.SignInAsync(_client, _data.OrgAdminA);
        var laptop = await RefreshCookie.SignInAsync(_client, _data.OrgAdminA);

        Assert.Equal(HttpStatusCode.NoContent, (await ChangeAsync(_client, caller.AccessToken, Body(), caller.RefreshToken)).Status);

        Assert.Equal(HttpStatusCode.Unauthorized, await RefreshStatusAsync(_client, phone.RefreshToken));
        Assert.Equal(HttpStatusCode.Unauthorized, await RefreshStatusAsync(_client, laptop.RefreshToken));
        Assert.Equal(HttpStatusCode.OK, await RefreshStatusAsync(_client, caller.RefreshToken));
    }

    [Fact]
    public async Task WithNoRefreshCookieEverySessionIsSignedOut()
    {
        var caller = await RefreshCookie.SignInAsync(_client, _data.OrgAdminA);
        await RefreshCookie.SignInAsync(_client, _data.OrgAdminA);

        Assert.Equal(HttpStatusCode.NoContent, (await ChangeAsync(_client, caller.AccessToken, Body(), refreshToken: null)).Status);

        Assert.Equal(0, await UnrevokedTokensAsync(postgres.ConnectionString, _data.OrgAdminA));
    }

    [Fact]
    public async Task ACookieOfAnotherAccountKeepsNothingAndLeavesThatAccountsSessionAlone()
    {
        var caller = await RefreshCookie.SignInAsync(_client, _data.OrgAdminA);
        var colleague = await RefreshCookie.SignInAsync(_client, _data.OrgUserA);

        Assert.Equal(HttpStatusCode.NoContent, (await ChangeAsync(_client, caller.AccessToken, Body(), colleague.RefreshToken)).Status);

        Assert.Equal(0, await UnrevokedTokensAsync(postgres.ConnectionString, _data.OrgAdminA));
        Assert.Equal(HttpStatusCode.OK, await RefreshStatusAsync(_client, colleague.RefreshToken));
    }

    [Fact]
    public async Task AColleaguesSessionsInTheSameOrganisationAreLeftAlone()
    {
        // Only the account's own tokens are revoked; the tenant filter alone would let a colleague's through.
        var caller = await RefreshCookie.SignInAsync(_client, _data.OrgAdminA);
        var colleague = await RefreshCookie.SignInAsync(_client, _data.OrgUserA);

        Assert.Equal(HttpStatusCode.NoContent, (await ChangeAsync(_client, caller.AccessToken, Body(), caller.RefreshToken)).Status);

        Assert.Equal(HttpStatusCode.OK, await RefreshStatusAsync(_client, colleague.RefreshToken));
    }

    [Fact]
    public async Task ARevokedCookieKeepsNothing()
    {
        // The cookie the caller had before a refresh rotated it: revoked, so not a live token.
        var caller = await RefreshCookie.SignInAsync(_client, _data.OrgAdminA);
        using var rotated = await RefreshCookie.RefreshAsync(_client, caller.RefreshToken);
        var current = await RefreshCookie.SessionFromAsync(rotated);

        Assert.Equal(HttpStatusCode.NoContent, (await ChangeAsync(_client, current.AccessToken, Body(), caller.RefreshToken)).Status);

        Assert.Equal(0, await UnrevokedTokensAsync(postgres.ConnectionString, _data.OrgAdminA));
    }

    [Fact]
    public async Task AnExpiredCookieKeepsNothing()
    {
        var caller = await RefreshCookie.SignInAsync(_client, _data.OrgAdminA);
        // The token expires at exactly its expiry (RefreshTokenBase.IsUsableAt).
        _clock.Advance(RefreshTokenBase.Lifetime);

        Assert.Equal(HttpStatusCode.NoContent, (await ChangeAsync(_client, caller.AccessToken, Body(), caller.RefreshToken)).Status);

        Assert.Equal(0, await UnrevokedTokensAsync(postgres.ConnectionString, _data.OrgAdminA));
    }

    [Fact]
    public async Task ACookieWhoseFamilySessionHasEndedKeepsNothing()
    {
        // A token whose own expiry has not passed but whose family started 30 days ago (FR-A2): only a token the
        // previous version wrote can be like this, so the row is set by hand.
        var caller = await RefreshCookie.SignInAsync(_client, _data.OrgAdminA);
        await UpdateTokenAsync(postgres.ConnectionString, caller.RefreshToken, "family_started_at = @start", "start", _clock.GetUtcNow() - RefreshTokenBase.SessionLifetime);

        Assert.Equal(HttpStatusCode.NoContent, (await ChangeAsync(_client, caller.AccessToken, Body(), caller.RefreshToken)).Status);

        Assert.Equal(0, await UnrevokedTokensAsync(postgres.ConnectionString, _data.OrgAdminA));
    }

    [Fact]
    public async Task ACookieWithNoFamilyStartKeepsNothing()
    {
        // Written by the previous version during the deploy that added family_started_at: its session end cannot
        // be told without the rest of the family, so it is signed out.
        var caller = await RefreshCookie.SignInAsync(_client, _data.OrgAdminA);
        await UpdateTokenAsync(postgres.ConnectionString, caller.RefreshToken, "family_started_at = @start", "start", DBNull.Value);

        Assert.Equal(HttpStatusCode.NoContent, (await ChangeAsync(_client, caller.AccessToken, Body(), caller.RefreshToken)).Status);

        Assert.Equal(0, await UnrevokedTokensAsync(postgres.ConnectionString, _data.OrgAdminA));
    }

    [Fact]
    public async Task AWrongCurrentPasswordIs400NamingThatFieldAndChangesNothing()
    {
        var caller = await RefreshCookie.SignInAsync(_client, _data.OrgAdminA);
        var other = await RefreshCookie.SignInAsync(_client, _data.OrgAdminA);

        var answer = await ChangeAsync(_client, caller.AccessToken, Body(currentPassword: "Not-the-password-9"), caller.RefreshToken);

        Assert.Equal(HttpStatusCode.BadRequest, answer.Status);
        Assert.Equal("application/problem+json", answer.ContentType);
        Assert.Equal([nameof(ChangePasswordRequest.CurrentPassword)], answer.Fields);
        Assert.Equal(HttpStatusCode.OK, await SignInStatusAsync(_client, _data.OrgAdminA, AuthTestData.Password));
        Assert.Equal(HttpStatusCode.OK, await RefreshStatusAsync(_client, other.RefreshToken));
    }

    [Fact]
    public async Task AnInvalidNewPasswordGetsTheSame400WhetherTheCurrentPasswordIsRightOrWrong()
    {
        // The order of checks (SPEC FR-A3): the request checks come before the current password, so a stolen
        // token cannot confirm a guess by sending a new password that is sure to be refused.
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);

        var rightGuess = await ChangeAsync(_client, token, Body(newPassword: "short"));
        var wrongGuess = await ChangeAsync(_client, token, Body(currentPassword: "Not-the-password-9", newPassword: "short"));

        Assert.Equal(HttpStatusCode.BadRequest, rightGuess.Status);
        Assert.Equal([nameof(ChangePasswordRequest.NewPassword)], rightGuess.Fields);
        Assert.Equal(ErrorsOf(rightGuess.Body), ErrorsOf(wrongGuess.Body));
        Assert.Equal(rightGuess.Status, wrongGuess.Status);
        Assert.Equal(HttpStatusCode.OK, await SignInStatusAsync(_client, _data.OrgAdminA, AuthTestData.Password));
    }

    [Fact]
    public async Task ADemoAccountWithAValidNewPasswordAndAWrongCurrentPasswordIs403()
    {
        // The demo refusal comes before the current password is checked.
        var demo = await AuthTestData.AddDemoAppUserAsync(_factory, _data.TenantA);
        var token = await AuthTestData.SignInAsync(_client, demo);

        var answer = await ChangeAsync(_client, token, Body(currentPassword: "Not-the-password-9"));

        Assert.Equal(HttpStatusCode.Forbidden, answer.Status);
        Assert.Equal("application/problem+json", answer.ContentType);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ADemoAccountWithAnInvalidNewPasswordIs400NamingOnlyTheNewPassword(bool superAdmin)
    {
        // The request checks come before the demo refusal (FR-A3), for the demo Super Admin too (FR-A4).
        var demo = superAdmin
            ? await AuthTestData.AddDemoPlatformUserAsync(_factory)
            : await AuthTestData.AddDemoAppUserAsync(_factory, _data.TenantA);
        var token = await AuthTestData.SignInAsync(_client, demo);

        var answer = await ChangeAsync(_client, token, Body(newPassword: "Short-7"));

        Assert.Equal(HttpStatusCode.BadRequest, answer.Status);
        Assert.Equal([nameof(ChangePasswordRequest.NewPassword)], answer.Fields);
    }

    [Fact]
    public async Task ADemoAccountWithTheRightCurrentPasswordIs403AndKeepsItsPassword()
    {
        var demo = await AuthTestData.AddDemoAppUserAsync(_factory, _data.TenantA);
        var caller = await RefreshCookie.SignInAsync(_client, demo);
        var other = await RefreshCookie.SignInAsync(_client, demo);

        var answer = await ChangeAsync(_client, caller.AccessToken, Body(), caller.RefreshToken);

        Assert.Equal(HttpStatusCode.Forbidden, answer.Status);
        Assert.Equal(HttpStatusCode.OK, await SignInStatusAsync(_client, demo, AuthTestData.Password));
        Assert.Equal(HttpStatusCode.OK, await RefreshStatusAsync(_client, other.RefreshToken));
    }

    [Theory]
    [InlineData(7, HttpStatusCode.BadRequest)]
    [InlineData(8, HttpStatusCode.NoContent)]
    [InlineData(256, HttpStatusCode.NoContent)]
    [InlineData(257, HttpStatusCode.BadRequest)]
    public async Task TheNewPasswordIs8To256Characters(int length, HttpStatusCode expected)
    {
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        var newPassword = new string('n', length);

        var answer = await ChangeAsync(_client, token, Body(newPassword: newPassword));

        Assert.Equal(expected, answer.Status);
        if (expected == HttpStatusCode.BadRequest)
        {
            Assert.Equal([nameof(ChangePasswordRequest.NewPassword)], answer.Fields);
        }
        else
        {
            Assert.Equal(HttpStatusCode.OK, await SignInStatusAsync(_client, _data.OrgAdminA, newPassword));
        }
    }

    [Fact]
    public async Task AnyKindsOfCharactersAreAllowed()
    {
        // No rules on kinds of characters (SPEC FR-A3): eight of one lower-case letter is a valid new password.
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);

        Assert.Equal(HttpStatusCode.NoContent, (await ChangeAsync(_client, token, Body(newPassword: "aaaaaaaa"))).Status);
    }

    [Fact]
    public async Task ANewPasswordOfOnlyWhiteSpaceIs400()
    {
        // Sign-in refuses a password of only white space (LoginRequestValidator), so it could never be used.
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);

        var answer = await ChangeAsync(_client, token, Body(newPassword: new string(' ', 8)));

        Assert.Equal(HttpStatusCode.BadRequest, answer.Status);
        Assert.Equal([nameof(ChangePasswordRequest.NewPassword)], answer.Fields);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(257)]
    public async Task TheCurrentPasswordIsGivenAndAtMost256Characters(int length)
    {
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);

        var answer = await ChangeAsync(_client, token, Body(currentPassword: new string('c', length)));

        Assert.Equal(HttpStatusCode.BadRequest, answer.Status);
        Assert.Equal([nameof(ChangePasswordRequest.CurrentPassword)], answer.Fields);
    }

    [Fact]
    public async Task ANewPasswordTheSameAsTheCurrentOneIs400()
    {
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);

        var answer = await ChangeAsync(_client, token, Body(newPassword: AuthTestData.Password));

        Assert.Equal(HttpStatusCode.BadRequest, answer.Status);
        Assert.Equal([nameof(ChangePasswordRequest.NewPassword)], answer.Fields);
    }

    [Fact]
    public async Task WithoutAnAccessTokenItIs401()
    {
        var answer = await ChangeAsync(_client, accessToken: null, Body());

        Assert.Equal(HttpStatusCode.Unauthorized, answer.Status);
        Assert.Equal(HttpStatusCode.OK, await SignInStatusAsync(_client, _data.OrgAdminA, AuthTestData.Password));
    }

    [Fact]
    public async Task ARefreshThatWaitsOnTheChangeIsRefusedAndItsSessionSignedOut()
    {
        // Another session refreshes while the change holds its locks: the rotation waits on the account row before
        // it touches its token, then finds the token revoked by the change, so it issues no successor and is refused.
        var hook = new WhileTheChangeHoldsItsLocks();
        await using var factory = WithHook(hook);
        using var client = factory.CreateClient(RefreshCookie.NoCookieJar);
        var caller = await RefreshCookie.SignInAsync(client, _data.OrgAdminA);
        var phone = await RefreshCookie.SignInAsync(client, _data.OrgAdminA);
        Task<HttpStatusCode>? refresh = null;
        hook.Run = async () =>
        {
            refresh = Task.Run(() => RefreshStatusAsync(client, phone.RefreshToken));
            await WaitForALockWaitAsync("FOR KEY SHARE");
        };

        Assert.Equal(HttpStatusCode.NoContent, (await ChangeAsync(client, caller.AccessToken, Body(), caller.RefreshToken)).Status);

        Assert.NotNull(refresh);
        Assert.Equal(HttpStatusCode.Unauthorized, await refresh);
        Assert.Equal(1, await UnrevokedTokensAsync(postgres.ConnectionString, _data.OrgAdminA));
        Assert.Equal(HttpStatusCode.OK, await RefreshStatusAsync(client, caller.RefreshToken));
    }

    [Fact]
    public async Task ALogoutThatWaitsOnTheChangeDoesNotMakeItFail()
    {
        // Another session signs out while the change holds its locks: the logout's UPDATE of its token waits on the
        // token row the change locked, instead of changing it under the change, which would make the change's save
        // fail after a right current password.
        var hook = new WhileTheChangeHoldsItsLocks();
        await using var factory = WithHook(hook);
        using var client = factory.CreateClient(RefreshCookie.NoCookieJar);
        var caller = await RefreshCookie.SignInAsync(client, _data.OrgAdminA);
        var phone = await RefreshCookie.SignInAsync(client, _data.OrgAdminA);
        Task<HttpStatusCode>? logout = null;
        hook.Run = async () =>
        {
            logout = Task.Run(async () =>
            {
                using var response = await RefreshCookie.LogoutAsync(client, phone.AccessToken, phone.RefreshToken);
                return response.StatusCode;
            });
            await WaitForALockWaitAsync("refresh_token");
        };

        Assert.Equal(HttpStatusCode.NoContent, (await ChangeAsync(client, caller.AccessToken, Body(), caller.RefreshToken)).Status);

        Assert.NotNull(logout);
        Assert.Equal(HttpStatusCode.NoContent, await logout);
        Assert.Equal(1, await UnrevokedTokensAsync(postgres.ConnectionString, _data.OrgAdminA));
        Assert.Equal(HttpStatusCode.OK, await SignInStatusAsync(client, _data.OrgAdminA, NewPassword));
    }

    [Fact]
    public async Task ARefreshThatHoldsTheAccountBeforeTheChangeFinishesFirstAndItsNewTokenIsSignedOut()
    {
        // The deadlock order (review round 2): a rotation has started and holds the account row (FOR KEY SHARE)
        // but has not yet touched its token when the change starts. The change waits for the account row; the
        // rotation, which needs nothing the change holds, finishes; then the change revokes its new token.
        var hook = new BeforeARotationSaves();
        await using var factory = WithHook(hook);
        using var client = factory.CreateClient(RefreshCookie.NoCookieJar);
        var caller = await RefreshCookie.SignInAsync(client, _data.OrgAdminA);
        var phone = await RefreshCookie.SignInAsync(client, _data.OrgAdminA);
        Task<Answer>? change = null;
        hook.Run = async () =>
        {
            change = Task.Run(() => ChangeAsync(client, caller.AccessToken, Body(), caller.RefreshToken));
            await WaitForALockWaitAsync("FOR UPDATE");
        };

        using var rotated = await RefreshCookie.RefreshAsync(client, phone.RefreshToken);

        Assert.Equal(HttpStatusCode.OK, rotated.StatusCode);
        var phoneNext = await RefreshCookie.SessionFromAsync(rotated);
        Assert.NotNull(change);
        Assert.Equal(HttpStatusCode.NoContent, (await change).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, await RefreshStatusAsync(client, phoneNext.RefreshToken));
        Assert.Equal(1, await UnrevokedTokensAsync(postgres.ConnectionString, _data.OrgAdminA));
    }

    [Fact]
    public async Task ARefreshThatCommitsWhileTheChangeWaitsHasItsNewTokenSignedOutToo()
    {
        // The other order: a rotation has revoked its token and inserted the successor, uncommitted, when the change
        // starts. The successor's foreign key check holds the account row (FOR KEY SHARE), so the change's lock on it
        // waits until the rotation commits, and then reads the successor and revokes it too.
        var hook = new WhileARotationCommits();
        await using var factory = new ApiFactory(postgres.ConnectionString, services =>
            services.ConfigureDbContext<FleetCheckDbContext>(options => options.AddInterceptors(hook)));
        using var client = factory.CreateClient(RefreshCookie.NoCookieJar);
        var caller = await RefreshCookie.SignInAsync(client, _data.OrgAdminA);
        var phone = await RefreshCookie.SignInAsync(client, _data.OrgAdminA);
        Task<Answer>? change = null;
        hook.Run = async () =>
        {
            change = Task.Run(() => ChangeAsync(client, caller.AccessToken, Body(), caller.RefreshToken));
            await WaitForALockWaitAsync("FOR UPDATE");
        };

        using var rotated = await RefreshCookie.RefreshAsync(client, phone.RefreshToken);
        var phoneNext = await RefreshCookie.SessionFromAsync(rotated);

        Assert.NotNull(change);
        Assert.Equal(HttpStatusCode.NoContent, (await change).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, await RefreshStatusAsync(client, phoneNext.RefreshToken));
        Assert.Equal(1, await UnrevokedTokensAsync(postgres.ConnectionString, _data.OrgAdminA));
    }

    [Fact]
    public async Task ASignInWithTheOldPasswordThatWaitsOnTheChangeFails()
    {
        // The sign-in checked the old password before the change committed; it issues its token only while the
        // stored hash is still the one it checked, under a lock the change holds, so it fails. A platform user, so
        // platform_user and platform_refresh_token are covered too.
        var hook = new WhileTheChangeHoldsItsLocks();
        await using var factory = WithHook(hook);
        using var client = factory.CreateClient(RefreshCookie.NoCookieJar);
        var caller = await RefreshCookie.SignInAsync(client, _data.SuperAdmin);
        Task<HttpStatusCode>? signIn = null;
        hook.Run = async () =>
        {
            signIn = Task.Run(() => SignInStatusAsync(client, _data.SuperAdmin, AuthTestData.Password));
            await WaitForALockWaitAsync("FOR SHARE");
        };

        Assert.Equal(HttpStatusCode.NoContent, (await ChangeAsync(client, caller.AccessToken, Body(), caller.RefreshToken)).Status);

        Assert.NotNull(signIn);
        Assert.Equal(HttpStatusCode.Unauthorized, await signIn);
        Assert.Equal(1, await UnrevokedTokensAsync(postgres.ConnectionString, _data.SuperAdmin));
    }

    [Fact]
    public async Task ASignInThatHoldsTheAccountFirstHasItsSessionSignedOutByTheChange()
    {
        // The other order: the sign-in holds the account row while it saves its token, and the change waits for it,
        // then finds the new token and revokes it.
        var hook = new WhileASignInHoldsTheAccount();
        await using var factory = WithHook(hook);
        using var client = factory.CreateClient(RefreshCookie.NoCookieJar);
        var caller = await RefreshCookie.SignInAsync(client, _data.OrgAdminA);
        Task<Answer>? change = null;
        hook.Run = async () =>
        {
            change = Task.Run(() => ChangeAsync(client, caller.AccessToken, Body(), caller.RefreshToken));
            await WaitForALockWaitAsync("FOR UPDATE");
        };

        var late = await RefreshCookie.SignInAsync(client, _data.OrgAdminA);

        Assert.NotNull(change);
        Assert.Equal(HttpStatusCode.NoContent, (await change).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, await RefreshStatusAsync(client, late.RefreshToken));
        Assert.Equal(HttpStatusCode.OK, await RefreshStatusAsync(client, caller.RefreshToken));
    }

    [Fact]
    public async Task WhenTheChangeFailsBeforeItCommitsNothingIsSaved()
    {
        // One transaction (SPEC FR-A3): a failure after the save and before the commit leaves the password and
        // every session as they were.
        var hook = new WhileTheChangeHoldsItsLocks { AfterTheSave = true, Run = () => throw new InvalidOperationException("Test failure before the commit.") };
        await using var factory = WithHook(hook);
        using var client = factory.CreateClient(RefreshCookie.NoCookieJar);
        var caller = await RefreshCookie.SignInAsync(client, _data.OrgAdminA);
        var phone = await RefreshCookie.SignInAsync(client, _data.OrgAdminA);

        var answer = await ChangeAsync(client, caller.AccessToken, Body(), caller.RefreshToken);

        Assert.Equal(HttpStatusCode.InternalServerError, answer.Status);
        Assert.Equal(HttpStatusCode.OK, await SignInStatusAsync(client, _data.OrgAdminA, AuthTestData.Password));
        Assert.Equal(HttpStatusCode.OK, await RefreshStatusAsync(client, phone.RefreshToken));
    }

    [Fact]
    public async Task ACallerWhoDropsTheConnectionAfterARightGuessStillChangesThePassword()
    {
        // A right guess is answered later than a wrong one, so a caller could drop the connection when no quick 400
        // comes back. The request is aborted after the password check and before the save; the change still saves
        // and commits, so the guess cannot be confirmed with nothing changed.
        var hook = new WhileTheChangeHoldsItsLocks();
        await using var factory = WithHook(hook);
        using var client = factory.CreateClient(RefreshCookie.NoCookieJar);
        var caller = await RefreshCookie.SignInAsync(client, _data.OrgAdminA);
        var phone = await RefreshCookie.SignInAsync(client, _data.OrgAdminA);
        using var drop = new CancellationTokenSource();
        hook.Run = async () =>
        {
            // Runs inside the request: drop the connection, then wait until the server has seen it.
            var aborted = factory.Services.GetRequiredService<IHttpContextAccessor>().HttpContext?.RequestAborted
                ?? throw new InvalidOperationException("No request.");
            await drop.CancelAsync();
            var waited = Stopwatch.StartNew();
            while (!aborted.IsCancellationRequested && waited.Elapsed < TimeSpan.FromSeconds(30))
            {
                await Task.Delay(TimeSpan.FromMilliseconds(10), CancellationToken.None);
            }

            Assert.True(aborted.IsCancellationRequested, "The server saw the request aborted.");
        };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ChangeAsync(client, caller.AccessToken, Body(), caller.RefreshToken, cancellationToken: drop.Token));

        // The change commits after the client has gone; wait for it (readiness check, bounded).
        var done = Stopwatch.StartNew();
        while (await UnrevokedTokensAsync(postgres.ConnectionString, _data.OrgAdminA) != 1 && done.Elapsed < TimeSpan.FromSeconds(30))
        {
            await Task.Delay(TimeSpan.FromMilliseconds(20));
        }

        Assert.Equal(HttpStatusCode.Unauthorized, await RefreshStatusAsync(client, phone.RefreshToken));
        Assert.Equal(HttpStatusCode.Unauthorized, await SignInStatusAsync(client, _data.OrgAdminA, AuthTestData.Password));
        Assert.Equal(HttpStatusCode.OK, await SignInStatusAsync(client, _data.OrgAdminA, NewPassword));
    }

    [Fact]
    public async Task ADemoSuperAdminWithAValidNewPasswordAndAWrongCurrentPasswordIs403AndKeepsEverything()
    {
        // FR-A4: the demo Super Admin too.
        var demo = await AuthTestData.AddDemoPlatformUserAsync(_factory);
        var caller = await RefreshCookie.SignInAsync(_client, demo);
        var other = await RefreshCookie.SignInAsync(_client, demo);

        var answer = await ChangeAsync(_client, caller.AccessToken, Body(currentPassword: "Not-the-password-9"), caller.RefreshToken);

        Assert.Equal(HttpStatusCode.Forbidden, answer.Status);
        Assert.Equal(HttpStatusCode.OK, await SignInStatusAsync(_client, demo, AuthTestData.Password));
        Assert.Equal(HttpStatusCode.OK, await RefreshStatusAsync(_client, other.RefreshToken));
    }

    private ApiFactory WithHook(SaveChangesInterceptor hook) =>
        new(postgres.ConnectionString, services => services.ConfigureDbContext<FleetCheckDbContext>(options => options.AddInterceptors(hook)));

    // Readiness check, not a sleep: polls until another connection waits on a row lock in a query containing
    // `queryText`. Each test class has its own database server, so no other test's wait is seen.
    private async Task WaitForALockWaitAsync(string queryText)
    {
        await using var connection = new NpgsqlConnection(postgres.ConnectionString);
        await connection.OpenAsync();
        var waited = Stopwatch.StartNew();
        while (true)
        {
            await using var command = new NpgsqlCommand(
                "SELECT count(*) FROM pg_stat_activity WHERE wait_event_type = 'Lock' AND position(@text in query) > 0", connection);
            command.Parameters.AddWithValue("text", queryText);
            if (Convert.ToInt64(await command.ExecuteScalarAsync(), CultureInfo.InvariantCulture) > 0)
            {
                return;
            }

            if (waited.Elapsed > TimeSpan.FromSeconds(30))
            {
                throw new TimeoutException($"No query containing '{queryText}' waited on a lock.");
            }

            await Task.Delay(TimeSpan.FromMilliseconds(20));
        }
    }

    private static string ErrorsOf(string body)
    {
        using var json = JsonDocument.Parse(body);
        return json.RootElement.GetProperty("errors").GetRawText();
    }

    // Runs `Run` once, when the save of a password change starts (before it reaches the database), or with
    // AfterTheSave, once the save has run and before the commit. The change holds its locks either way.
    private sealed class WhileTheChangeHoldsItsLocks : SaveChangesInterceptor
    {
        public Func<Task>? Run { get; set; }

        public bool AfterTheSave { get; init; }

        private bool _ran;

        // Set when a password change's save starts: once it has run, its entries are no longer marked modified.
        private bool _savingAPassword;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            _savingAPassword = ChangesAPassword(eventData);
            if (!AfterTheSave && _savingAPassword)
            {
                await RunOnceAsync();
            }

            return result;
        }

        public override async ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
        {
            if (AfterTheSave && _savingAPassword)
            {
                await RunOnceAsync();
            }

            return result;
        }

        // A password change saves a modified password hash; nothing else does.
        private static bool ChangesAPassword(DbContextEventData eventData) =>
            eventData.Context?.ChangeTracker.Entries()
                .Any(e => e.Entity is IUserAccount && e.State == EntityState.Modified && e.Property(nameof(IUserAccount.PasswordHash)).IsModified) == true;

        private async Task RunOnceAsync()
        {
            if (Run is { } run && !_ran)
            {
                _ran = true;
                await run();
            }
        }
    }

    // Runs `Run` once, when a sign-in's save of its new refresh token starts: the sign-in then holds the account
    // row (FOR SHARE) inside its transaction.
    private sealed class WhileASignInHoldsTheAccount : SaveChangesInterceptor
    {
        public Func<Task>? Run { get; set; }

        private bool _ran;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            var issuing = eventData.Context?.ChangeTracker.Entries<RefreshTokenBase>().Any(e => e.State == EntityState.Added) == true
                && eventData.Context.Database.CurrentTransaction is not null;
            if (Run is { } run && issuing && !_ran)
            {
                _ran = true;
                await run();
            }

            return result;
        }
    }

    // Runs `Run` once, when a rotation's transaction is about to commit: its UPDATE and INSERT are done and it
    // holds the old token row's lock. A rotation's save has run by then, so its entries are no longer marked
    // modified; it is told by what it tracks: a revoked token and a live one, and no account (a password change
    // tracks the account).
    private sealed class WhileARotationCommits : DbTransactionInterceptor
    {
        public Func<Task>? Run { get; set; }

        private bool _ran;

        public override async ValueTask<InterceptionResult> TransactionCommittingAsync(
            DbTransaction transaction, TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
        {
            var tracker = eventData.Context?.ChangeTracker;
            var tokens = tracker?.Entries<RefreshTokenBase>().ToList() ?? [];
            var rotating = tokens.Any(e => e.Entity.RevokedAt is not null) && tokens.Any(e => e.Entity.RevokedAt is null)
                && tracker?.Entries<IUserAccount>().Any() == false;
            if (Run is { } run && rotating && !_ran)
            {
                _ran = true;
                await run();
            }

            return result;
        }
    }

    // Runs `Run` once, when a rotation's save starts: the rotation then holds the account row (FOR KEY SHARE) and
    // has not yet sent its UPDATE and INSERT.
    private sealed class BeforeARotationSaves : SaveChangesInterceptor
    {
        public Func<Task>? Run { get; set; }

        private bool _ran;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            var tokens = eventData.Context?.ChangeTracker.Entries<RefreshTokenBase>().ToList() ?? [];
            var rotating = tokens.Any(e => e.State == EntityState.Added) && tokens.Any(e => e.State == EntityState.Modified);
            if (Run is { } run && rotating && !_ran)
            {
                _ran = true;
                await run();
            }

            return result;
        }
    }
}
