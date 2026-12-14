using FleetCheck.Domain.Users;

namespace FleetCheck.Domain.Tests.Users;

/// <summary>
/// FR-A4: the demo accounts' credentials are public, so a demo account cannot change its password and
/// cannot delete organisations or users, the demo Super Admin included. Other accounts can.
/// </summary>
public class DemoAccountRulesTests
{
    public static TheoryData<IUserAccount> DemoAccounts => new()
    {
        new AppUser("demo-admin@example.com", "Demo admin", "old-hash", isDemo: true),
        new PlatformUser("demo-super@example.com", "Demo super", "old-hash", isDemo: true),
    };

    public static TheoryData<IUserAccount> OrdinaryAccounts => new()
    {
        new AppUser("admin@example.com", "Admin", "old-hash"),
        new PlatformUser("super@example.com", "Super", "old-hash"),
    };

    [Theory]
    [MemberData(nameof(DemoAccounts))]
    public void ADemoAccountCannotChangeItsPassword(IUserAccount account)
    {
        Assert.Throws<DemoAccountRestrictedException>(() => ChangePassword(account, "new-hash"));
        Assert.Equal("old-hash", account.PasswordHash);
    }

    [Theory]
    [MemberData(nameof(OrdinaryAccounts))]
    public void AnOrdinaryAccountCanChangeItsPassword(IUserAccount account)
    {
        ChangePassword(account, "new-hash");

        Assert.Equal("new-hash", account.PasswordHash);
    }

    [Theory]
    [MemberData(nameof(DemoAccounts))]
    public void ADemoAccountCannotDeleteOrganisationsOrUsers(IUserAccount actor)
    {
        Assert.Throws<DemoAccountRestrictedException>(() => DemoAccountRules.EnsureMayDelete(actor));
    }

    [Theory]
    [MemberData(nameof(OrdinaryAccounts))]
    public void AnOrdinaryAccountMayDeleteOrganisationsAndUsers(IUserAccount actor)
    {
        DemoAccountRules.EnsureMayDelete(actor);
    }

    [Theory]
    [InlineData("Renamed")]
    [InlineData("Demo admin")] // The same name: still refused, not a change EF would skip.
    public void ASharedAccountCannotBeRenamedThroughTheOrganisation(string name)
    {
        // FR-A4: only the Super Admin may rename a shared account; AppUser.UpdateProfile is the organisation's path.
        var shared = new AppUser("demo-admin@example.com", "Demo admin", "old-hash", isDemo: true);

        Assert.Throws<DemoAccountRestrictedException>(() => shared.UpdateProfile(name, phone: null, jobTitle: null));
        Assert.Equal("Demo admin", shared.DisplayName);
        Assert.Throws<DemoAccountRestrictedException>(() => DemoAccountRules.EnsureOrganisationMayChange(shared));
    }

    [Fact]
    public void AnOrdinaryAccountCanBeRenamed()
    {
        var user = new AppUser("admin@example.com", "Admin", "old-hash");

        user.UpdateProfile("  New Name  ", phone: null, jobTitle: null);

        Assert.Equal("New Name", user.DisplayName);
        DemoAccountRules.EnsureOrganisationMayChange(user);
    }

    [Fact]
    public void AnAccountIsNotADemoAccountUnlessSaidSo()
    {
        Assert.False(new AppUser("a@example.com", "A", "hash").IsDemo);
        Assert.False(new PlatformUser("s@example.com", "S", "hash").IsDemo);
    }

    private static void ChangePassword(IUserAccount account, string hash)
    {
        switch (account)
        {
            case AppUser user:
                user.ChangePassword(hash);
                break;
            case PlatformUser user:
                user.ChangePassword(hash);
                break;
            default:
                throw new InvalidOperationException("Unknown account type.");
        }
    }
}
