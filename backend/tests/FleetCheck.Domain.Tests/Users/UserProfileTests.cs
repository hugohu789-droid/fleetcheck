using FleetCheck.Domain.Users;

namespace FleetCheck.Domain.Tests.Users;

/// <summary>
/// specs/users.md, FR-U1 and FR-A4: the fields an Org Admin edits, disabling, enabling and a password reset, and the
/// shared account (FR-A4) that none of them may change.
/// </summary>
public class UserProfileTests
{
    private const string _hash = "AQAAAAIAAYagAAAAEExampleHashOnly";
    private static readonly DateTimeOffset _at = new(2026, 12, 12, 1, 0, 0, TimeSpan.Zero);

    private static AppUser NewUser() => AppUser.WithTemporaryPassword("pat@example.com", "Pat", _hash);

    private static AppUser Shared() => new("demo@example.com", "Demo", _hash, isDemo: true);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ABlankOptionalFieldIsNull(string? value) =>
        Assert.Null(UserFields.Optional(value, UserFields.PhoneMaxLength, "phone"));

    [Fact]
    public void AnOptionalFieldIsTrimmedAndMayReachItsLimit()
    {
        Assert.Equal("021 555 0100", UserFields.Optional("  021 555 0100 ", UserFields.PhoneMaxLength, "phone"));
        var atLimit = new string('j', UserFields.JobTitleMaxLength);
        Assert.Equal(atLimit, UserFields.Optional($" {atLimit} ", UserFields.JobTitleMaxLength, "jobTitle"));
    }

    [Fact]
    public void AnOptionalFieldOverItsLimitIsRefusedByName()
    {
        var error = Assert.Throws<ArgumentException>(() => UserFields.Optional(new string('1', 31), UserFields.PhoneMaxLength, "phone"));
        Assert.Equal("phone", error.ParamName);
    }

    [Theory]
    [InlineData("021\n555")]
    [InlineData("Driver\u0007")]
    [InlineData("Depot\tlead")]
    public void AnOptionalFieldThatIsNotPlainTextIsRefused(string value)
    {
        var error = Assert.Throws<ArgumentException>(() => UserFields.Optional(value, UserFields.JobTitleMaxLength, "jobTitle"));
        Assert.Equal("jobTitle", error.ParamName);
    }

    [Fact]
    public void UpdateProfileSetsTheFields()
    {
        var user = NewUser();

        user.UpdateProfile(" Pat Lee ", " ", "Mechanic");

        Assert.Equal(("Pat Lee", null, "Mechanic"), (user.DisplayName, user.Phone, user.JobTitle));
    }

    [Fact]
    public void DisableRecordsWhenAndByWhomAndEnableClearsThem()
    {
        var user = NewUser();
        var admin = Guid.NewGuid();

        user.Disable(admin, _at);
        Assert.Equal((UserStatus.Disabled, _at, admin), (user.Status, user.DisabledAt, user.DisabledBy));

        user.Enable();
        Assert.Equal((UserStatus.Active, null, null), (user.Status, user.DisabledAt, user.DisabledBy));
    }

    [Fact]
    public void DisablingADisabledUserKeepsTheFirstDisable()
    {
        var user = NewUser();
        var first = Guid.NewGuid();
        user.Disable(first, _at);

        user.Disable(Guid.NewGuid(), _at.AddDays(1));

        Assert.Equal((_at, first), (user.DisabledAt, user.DisabledBy));
    }

    [Fact]
    public void AResetSetsTheNewHashAndTheMark()
    {
        var user = new AppUser("pat@example.com", "Pat", _hash);

        user.ResetPassword("AQAAAAIAAYagAAAAENewHashOnly");

        Assert.Equal(("AQAAAAIAAYagAAAAENewHashOnly", true), (user.PasswordHash, user.MustChangePassword));
    }

    public static TheoryData<Action<AppUser>> Changes => new()
    {
        u => u.UpdateProfile("Changed", null, null),
        u => u.Disable(Guid.NewGuid(), _at),
        u => u.Enable(),
        u => u.ResetPassword("AQAAAAIAAYagAAAAENewHashOnly"),
    };

    [Theory]
    [MemberData(nameof(Changes))]
    public void ASharedAccountIsRefusedEveryChange(Action<AppUser> change)
    {
        var user = Shared();

        Assert.Throws<DemoAccountRestrictedException>(() => change(user));
        Assert.Equal(("Demo", UserStatus.Active, _hash, false), (user.DisplayName, user.Status, user.PasswordHash, user.MustChangePassword));
    }
}
