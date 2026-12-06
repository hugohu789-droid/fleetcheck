using FleetCheck.Domain.Logs;

namespace FleetCheck.Domain.Tests.Logs;

/// <summary>
/// SPEC FR-L2: a refusal has a reason from its own fixed list, any other event has none, and the user agent is
/// at most 512 characters.
/// </summary>
public class SecurityLogEntryTests
{
    private static readonly DateTimeOffset _at = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(SecurityEventType.SignInRefused, SecurityEventReason.WrongPassword)]
    [InlineData(SecurityEventType.SignInRefused, SecurityEventReason.RateLimited)]
    [InlineData(SecurityEventType.PasswordChangeRefused, SecurityEventReason.DemoAccount)]
    [InlineData(SecurityEventType.PasswordChangeRefused, SecurityEventReason.InvalidRequest)]
    [InlineData(SecurityEventType.SignInSucceeded, null)]
    [InlineData(SecurityEventType.SignedOut, null)]
    [InlineData(SecurityEventType.PasswordChanged, null)]
    public void AnEventWithAReasonOfItsOwnIsAccepted(SecurityEventType type, SecurityEventReason? reason)
    {
        var entry = new SecurityLogEntry(Guid.NewGuid(), _at, type, reason, clientIp: null, userAgent: null);

        Assert.Equal((type, reason), (entry.Event, entry.Reason));
    }

    [Theory]
    [InlineData(SecurityEventType.SignInRefused, null)]
    [InlineData(SecurityEventType.SignInRefused, SecurityEventReason.WrongCurrentPassword)]
    [InlineData(SecurityEventType.PasswordChangeRefused, SecurityEventReason.NoAccount)]
    [InlineData(SecurityEventType.PasswordChangeRefused, null)]
    [InlineData(SecurityEventType.SignInSucceeded, SecurityEventReason.WrongPassword)]
    [InlineData(SecurityEventType.SignedOut, SecurityEventReason.InvalidRequest)]
    public void AReasonThatIsNotItsEventsIsRefused(SecurityEventType type, SecurityEventReason? reason)
    {
        Assert.Throws<ArgumentException>(() => new PlatformSecurityLogEntry(null, _at, type, reason, clientIp: null, userAgent: null));
    }

    [Fact]
    public void AUserAgentOf512CharactersIsKeptAndOneLongerOrEmptyIsRefused()
    {
        var entry = new SecurityLogEntry(null, _at, SecurityEventType.SignedOut, null, null, new string('a', 512));

        Assert.Equal(512, entry.UserAgent?.Length);
        Assert.Throws<ArgumentException>(() => new SecurityLogEntry(null, _at, SecurityEventType.SignedOut, null, null, new string('a', 513)));
        Assert.Throws<ArgumentException>(() => new SecurityLogEntry(null, _at, SecurityEventType.SignedOut, null, null, ""));
    }
}
