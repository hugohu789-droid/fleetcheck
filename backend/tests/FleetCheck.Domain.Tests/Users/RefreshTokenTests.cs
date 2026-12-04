using FleetCheck.Domain.Users;

namespace FleetCheck.Domain.Tests.Users;

/// <summary>FR-A2: a refresh token lasts 7 days, and once revoked stays revoked.</summary>
public class RefreshTokenTests
{
    private static readonly DateTimeOffset _issuedAt = new(2026, 12, 4, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ATokenLastsSevenDaysFromIssue()
    {
        var token = new RefreshToken(Guid.NewGuid(), Guid.NewGuid(), "hash", _issuedAt);

        Assert.Equal(_issuedAt.AddDays(7), token.ExpiresAt);
        Assert.True(token.IsUsableAt(_issuedAt));
        Assert.True(token.IsUsableAt(_issuedAt.AddDays(7).AddTicks(-1)));
        Assert.False(token.IsUsableAt(_issuedAt.AddDays(7)));
    }

    [Fact]
    public void ARevokedTokenIsNotUsableAndKeepsItsFirstRevocationTime()
    {
        var token = new PlatformRefreshToken(Guid.NewGuid(), Guid.NewGuid(), "hash", _issuedAt);

        token.Revoke(_issuedAt.AddHours(1));
        token.Revoke(_issuedAt.AddHours(2));

        Assert.Equal(_issuedAt.AddHours(1), token.RevokedAt);
        Assert.False(token.IsUsableAt(_issuedAt.AddHours(1)));
    }

    [Fact]
    public void ATokenNeedsAFamilyAndAHash()
    {
        Assert.Throws<ArgumentException>(() => new RefreshToken(Guid.NewGuid(), Guid.Empty, "hash", _issuedAt));
        Assert.Throws<ArgumentException>(() => new RefreshToken(Guid.NewGuid(), Guid.NewGuid(), " ", _issuedAt));
    }
}
