using FleetCheck.Domain.Users;

namespace FleetCheck.Domain.Tests.Users;

/// <summary>
/// FR-A1 (login with email) and FR-U1 (users): organisation users and platform users (Super Admins)
/// share the same rules for email, display name and password hash.
/// </summary>
public class UserTests
{
    private const string _hash = "AQAAAAIAAYagAAAAEExampleHashOnly";

    public static TheoryData<Func<string, string, string, IUserAccount>> Kinds => new()
    {
        (email, name, hash) => new AppUser(email, name, hash),
        (email, name, hash) => new PlatformUser(email, name, hash),
    };

    [Theory]
    [MemberData(nameof(Kinds))]
    public void EmailIsTrimmedAndLowerCasedSoItMatchesHoweverItIsTyped(Func<string, string, string, IUserAccount> create)
    {
        var user = create("  Pat.Lee@Example.CO.NZ ", "Pat Lee", _hash);

        Assert.Equal("pat.lee@example.co.nz", user.Email);
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void ANewUserIsActive(Func<string, string, string, IUserAccount> create) =>
        Assert.Equal(UserStatus.Active, create("pat@example.com", "Pat", _hash).Status);

    [Theory]
    [MemberData(nameof(Kinds))]
    public void DisplayNameIsTrimmed(Func<string, string, string, IUserAccount> create) =>
        Assert.Equal("Pat Lee", create("pat@example.com", "  Pat Lee  ", _hash).DisplayName);

    [Theory]
    [MemberData(nameof(Kinds))]
    public void AnEmailWithoutAnAtSignOrEmptyIsRejected(Func<string, string, string, IUserAccount> create)
    {
        Assert.Throws<ArgumentException>(() => create("not-an-email", "Pat", _hash));
        Assert.Throws<ArgumentException>(() => create("   ", "Pat", _hash));
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void EmailLengthIsCheckedAtTheLimit(Func<string, string, string, IUserAccount> create)
    {
        // 254 characters is the longest address SMTP can carry (RFC 5321 path limit, less the brackets).
        var atLimit = new string('a', UserFields.EmailMaxLength - "@example.com".Length) + "@example.com";

        Assert.Equal(UserFields.EmailMaxLength, create(atLimit, "Pat", _hash).Email.Length);
        Assert.Throws<ArgumentException>(() => create("a" + atLimit, "Pat", _hash));
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void DisplayNameIsRequiredAndLengthIsCheckedAtTheLimit(Func<string, string, string, IUserAccount> create)
    {
        Assert.Throws<ArgumentException>(() => create("pat@example.com", "  ", _hash));
        Assert.Equal(UserFields.DisplayNameMaxLength, create("pat@example.com", new string('x', UserFields.DisplayNameMaxLength), _hash).DisplayName.Length);
        Assert.Throws<ArgumentException>(() => create("pat@example.com", new string('x', UserFields.DisplayNameMaxLength + 1), _hash));
    }

    // PostgreSQL's text refuses NUL and a lone surrogate has no UTF-8 form, so neither could be saved; control
    // characters (C0, DEL and C1) are refused with them. Tabs and line breaks around the name are trimmed away first.
    [Theory]
    [MemberData(nameof(Kinds))]
    public void ControlCharactersAndUnpairedSurrogatesInADisplayNameAreRejected(Func<string, string, string, IUserAccount> create)
    {
        foreach (var name in _badNames)
        {
            Assert.Throws<ArgumentException>(() => create("pat@example.com", name, _hash));
        }

        var emoji = char.ConvertFromUtf32(0x1F600);
        Assert.Equal("Pat " + emoji, create("pat@example.com", "Pat " + emoji, _hash).DisplayName);
        Assert.Equal("Pat Lee", create("pat@example.com", (char)0x09 + "Pat Lee" + (char)0x0D + (char)0x0A, _hash).DisplayName);
    }

    [Fact]
    public void AChangedNameIsTrimmedAndKeepsTheSameLimits()
    {
        var user = new AppUser("pat@example.com", "Pat", _hash);

        foreach (var name in _badNames.Concat([null!, "", "   ", new string('x', UserFields.DisplayNameMaxLength + 1)]))
        {
            Assert.ThrowsAny<ArgumentException>(() => user.UpdateProfile(name, phone: null, jobTitle: null));
        }

        Assert.Equal("Pat", user.DisplayName);
        user.UpdateProfile("  Pat Lee  ", phone: null, jobTitle: null);
        Assert.Equal("Pat Lee", user.DisplayName);
    }

    // NUL in the middle and at the end, tab, DEL, a C1 control, a lone high and a lone low surrogate (in the
    // middle and at the end), and a pair in the wrong order.
    private static readonly string[] _badNames =
    [
        "Bad" + (char)0x00 + "Name",
        "Bad Name" + (char)0x00,
        "Bad" + (char)0x09 + "Name",
        "Bad" + (char)0x7F + "Name",
        "Bad" + (char)0x85 + "Name",
        "Bad" + (char)0xD800 + "Name",
        "Bad Name" + (char)0xD83D,
        "Bad" + (char)0xDC00 + "Name",
        "Bad" + (char)0xDE00 + (char)0xD83D + "Name",
    ];

    [Theory]
    [MemberData(nameof(Kinds))]
    public void APasswordHashIsRequired(Func<string, string, string, IUserAccount> create) =>
        Assert.Throws<ArgumentException>(() => create("pat@example.com", "Pat", " "));

    [Fact]
    public void DisablingAPlatformUserLeavesItDisabledAndKeepsEverythingElse()
    {
        // FR-A4: the old public Super Admin is disabled at start-up, never deleted; a second call changes nothing.
        var user = new PlatformUser("old@example.com", "Old", "hash", isDemo: true);

        user.Disable();
        user.Disable();

        Assert.Equal(UserStatus.Disabled, user.Status);
        Assert.Equal(("old@example.com", "Old", "hash", true), (user.Email, user.DisplayName, user.PasswordHash, user.IsDemo));
    }
}
