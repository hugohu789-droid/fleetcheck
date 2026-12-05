using System.Net;
using System.Text.Json;
using FleetCheck.Application.Auth;
using FleetCheck.Domain.Users;
using FleetCheck.Infrastructure.Persistence;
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
    public async Task ASessionRefreshedWhileThePasswordChangesIsStillSignedOut()
    {
        // Another session rotates its token after the change loaded the tokens and before it saves: the save
        // fails on that row's xmin, and the tokens are loaded again, which finds the successor and revokes it.
        var interceptor = new BeforeTheAccountIsSaved();
        await using var factory = new ApiFactory(postgres.ConnectionString, services =>
            services.ConfigureDbContext<FleetCheckDbContext>(options => options.AddInterceptors(interceptor)));
        using var client = factory.CreateClient(RefreshCookie.NoCookieJar);
        var caller = await RefreshCookie.SignInAsync(client, _data.OrgAdminA);
        var phone = await RefreshCookie.SignInAsync(client, _data.OrgAdminA);
        string? phoneNext = null;
        interceptor.Run = async () =>
        {
            using var rotated = await RefreshCookie.RefreshAsync(client, phone.RefreshToken);
            phoneNext = (await RefreshCookie.SessionFromAsync(rotated)).RefreshToken;
        };

        Assert.Equal(HttpStatusCode.NoContent, (await ChangeAsync(client, caller.AccessToken, Body(), caller.RefreshToken)).Status);

        Assert.True(interceptor.Runs == 1, "The rotation ran once, during the change.");
        Assert.NotNull(phoneNext);
        Assert.Equal(HttpStatusCode.Unauthorized, await RefreshStatusAsync(client, phoneNext));
        Assert.Equal(HttpStatusCode.OK, await RefreshStatusAsync(client, caller.RefreshToken));
    }

    [Fact]
    public async Task WhenTheRevocationsCannotBeSavedThePasswordDoesNotChangeEither()
    {
        // One transaction (SPEC FR-A3): another session's token row changes before every save, so every try
        // fails, and the new password hash is not saved without the revocations.
        var interceptor = new BeforeTheAccountIsSaved { RunEveryTime = true };
        await using var factory = new ApiFactory(postgres.ConnectionString, services =>
            services.ConfigureDbContext<FleetCheckDbContext>(options => options.AddInterceptors(interceptor)));
        using var client = factory.CreateClient(RefreshCookie.NoCookieJar);
        var caller = await RefreshCookie.SignInAsync(client, _data.OrgAdminA);
        var phone = await RefreshCookie.SignInAsync(client, _data.OrgAdminA);
        interceptor.Run = () => UpdateTokenAsync(postgres.ConnectionString, phone.RefreshToken, "updated_at = updated_at + @step", "step", TimeSpan.FromMilliseconds(1));

        var answer = await ChangeAsync(client, caller.AccessToken, Body(), caller.RefreshToken);

        Assert.Equal(HttpStatusCode.InternalServerError, answer.Status);
        Assert.True(interceptor.Runs > 1, "The save was tried again.");
        Assert.Equal(HttpStatusCode.OK, await SignInStatusAsync(client, _data.OrgAdminA, AuthTestData.Password));
        Assert.Equal(HttpStatusCode.OK, await RefreshStatusAsync(client, phone.RefreshToken));
    }

    [Fact]
    public async Task WhenTheAccountChangedSinceItWasLoadedItIs409AndNothingIsSaved()
    {
        // Another password change of the same account saved first: this one does not overwrite it.
        var interceptor = new BeforeTheAccountIsSaved();
        await using var factory = new ApiFactory(postgres.ConnectionString, services =>
            services.ConfigureDbContext<FleetCheckDbContext>(options => options.AddInterceptors(interceptor)));
        using var client = factory.CreateClient(RefreshCookie.NoCookieJar);
        var caller = await RefreshCookie.SignInAsync(client, _data.OrgAdminA);
        var phone = await RefreshCookie.SignInAsync(client, _data.OrgAdminA);
        interceptor.Run = async () =>
        {
            await using var connection = new NpgsqlConnection(postgres.ConnectionString);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand("UPDATE app_user SET updated_at = updated_at WHERE id = @id", connection);
            command.Parameters.AddWithValue("id", _data.OrgAdminA.Id);
            Assert.Equal(1, await command.ExecuteNonQueryAsync());
        };

        var answer = await ChangeAsync(client, caller.AccessToken, Body(), caller.RefreshToken);

        Assert.Equal(HttpStatusCode.Conflict, answer.Status);
        Assert.Equal("application/problem+json", answer.ContentType);
        Assert.Equal(HttpStatusCode.OK, await SignInStatusAsync(client, _data.OrgAdminA, AuthTestData.Password));
        Assert.Equal(HttpStatusCode.OK, await RefreshStatusAsync(client, phone.RefreshToken));
    }

    private static string ErrorsOf(string body)
    {
        using var json = JsonDocument.Parse(body);
        return json.RootElement.GetProperty("errors").GetRawText();
    }

    // Runs `Run` when a save that changes an account's password hash starts, before it reaches the database:
    // once, or on every try with RunEveryTime. Saves made by `Run` itself are not changes of a password.
    private sealed class BeforeTheAccountIsSaved : SaveChangesInterceptor
    {
        public Func<Task>? Run { get; set; }

        public bool RunEveryTime { get; init; }

        public int Runs { get; private set; }

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            var changingPassword = eventData.Context?.ChangeTracker.Entries<AppUser>()
                .Any(e => e.State == EntityState.Modified && e.Property(u => u.PasswordHash).IsModified) == true;
            if (Run is { } run && changingPassword && (RunEveryTime || Runs == 0))
            {
                Runs++;
                await run();
            }

            return result;
        }
    }
}
