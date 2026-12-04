using FleetCheck.Domain.Users;

namespace FleetCheck.Domain.Tests.Users;

/// <summary>
/// FR-A2: a refresh token lasts 7 days, and once revoked stays revoked. Absolute session lifetime (SPEC
/// FR-A2): a sign-in starts a token family, and the family ends 30 days after that first sign-in, however
/// often it is refreshed.
/// </summary>
public class RefreshTokenTests
{
    private static readonly DateTimeOffset _signedInAt = new(2026, 12, 4, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ATokenLastsSevenDaysFromIssue()
    {
        var token = new RefreshToken(Guid.NewGuid(), Guid.NewGuid(), "hash", _signedInAt, familyStartedAt: _signedInAt);

        Assert.Equal(_signedInAt.AddDays(7), token.ExpiresAt);
        Assert.True(token.IsUsableAt(_signedInAt));
        Assert.True(token.IsUsableAt(_signedInAt.AddDays(7).AddTicks(-1)));
        Assert.False(token.IsUsableAt(_signedInAt.AddDays(7)));
    }

    [Fact]
    public void ATokenRecordsWhenItsFamilyStarted()
    {
        var issuedAt = _signedInAt.AddDays(6);

        var token = new PlatformRefreshToken(Guid.NewGuid(), Guid.NewGuid(), "hash", issuedAt, familyStartedAt: _signedInAt);

        Assert.Equal(_signedInAt, token.FamilyStartedAt);
        Assert.Equal(issuedAt.AddDays(7), token.ExpiresAt);
    }

    [Fact]
    public void ATokenIssuedLateInTheSessionExpiresWhenTheSessionEnds()
    {
        // Rotated on day 25: 7 days would reach day 32, but the family ends on day 30.
        var token = new RefreshToken(Guid.NewGuid(), Guid.NewGuid(), "hash", _signedInAt.AddDays(25), familyStartedAt: _signedInAt);

        Assert.Equal(_signedInAt.AddDays(30), token.ExpiresAt);
        Assert.True(token.IsUsableAt(_signedInAt.AddDays(30).AddTicks(-1)));
        Assert.False(token.IsUsableAt(_signedInAt.AddDays(30)));
    }

    [Fact]
    public void ATokenIssuedExactlySevenDaysBeforeTheSessionEndsKeepsItsFullSevenDays()
    {
        var token = new RefreshToken(Guid.NewGuid(), Guid.NewGuid(), "hash", _signedInAt.AddDays(23), familyStartedAt: _signedInAt);

        Assert.Equal(_signedInAt.AddDays(30), token.ExpiresAt);
    }

    [Fact]
    public void NoTokenCanBeIssuedOnceTheSessionHasEnded()
    {
        Assert.Throws<ArgumentException>(() =>
            new RefreshToken(Guid.NewGuid(), Guid.NewGuid(), "hash", _signedInAt.AddDays(30), familyStartedAt: _signedInAt));
    }

    [Fact]
    public void AFamilyCannotStartAfterItsTokenWasIssued()
    {
        Assert.Throws<ArgumentException>(() =>
            new RefreshToken(Guid.NewGuid(), Guid.NewGuid(), "hash", _signedInAt, familyStartedAt: _signedInAt.AddTicks(1)));
    }

    [Fact]
    public void ARevokedTokenIsNotUsableAndKeepsItsFirstRevocationTime()
    {
        var token = new PlatformRefreshToken(Guid.NewGuid(), Guid.NewGuid(), "hash", _signedInAt, familyStartedAt: _signedInAt);

        token.Revoke(_signedInAt.AddHours(1));
        token.Revoke(_signedInAt.AddHours(2));

        Assert.Equal(_signedInAt.AddHours(1), token.RevokedAt);
        Assert.False(token.IsUsableAt(_signedInAt.AddHours(1)));
    }

    [Fact]
    public void ATokenNeedsAFamilyAndAHash()
    {
        Assert.Throws<ArgumentException>(() => new RefreshToken(Guid.NewGuid(), Guid.Empty, "hash", _signedInAt, _signedInAt));
        Assert.Throws<ArgumentException>(() => new RefreshToken(Guid.NewGuid(), Guid.NewGuid(), " ", _signedInAt, _signedInAt));
    }
}
