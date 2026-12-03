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

    [Theory]
    [MemberData(nameof(Kinds))]
    public void APasswordHashIsRequired(Func<string, string, string, IUserAccount> create) =>
        Assert.Throws<ArgumentException>(() => create("pat@example.com", "Pat", " "));
}
