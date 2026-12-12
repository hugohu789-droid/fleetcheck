using FleetCheck.Domain.Authorization;
using FleetCheck.Domain.Users;

namespace FleetCheck.Domain.Tests.Users;

/// <summary>
/// SPEC 3.1 and FR-U2: organisation users get organisation roles only, so an Org Admin can never grant
/// Super Admin; platform users get platform roles only.
/// </summary>
public class RoleAssignmentTests
{
    private static readonly Role _superAdmin = new("super_admin", "Super Admin", RoleScope.Platform, isSystem: true);
    private static readonly Role _orgAdmin = new("org_admin", "Organisation Admin", RoleScope.Organisation, isSystem: true);

    [Fact]
    public void AnOrganisationUserCanHaveAnOrganisationRole()
    {
        var userId = Guid.CreateVersion7();

        var assignment = new UserRole(userId, OrganisationRole.CopyOf(_orgAdmin));

        Assert.Equal(userId, assignment.AppUserId);
        Assert.Equal(_orgAdmin.Id, assignment.RoleId);
    }

    [Fact]
    public void AnOrganisationUserCannotHaveAPlatformRole() =>
        // A user's role is always an organisation's, and a platform role cannot become one.
        Assert.Throws<InvalidOperationException>(() => OrganisationRole.CopyOf(_superAdmin));

    [Fact]
    public void AnOwnRoleGetsAGeneratedCodeAndNoTemplate()
    {
        var unique = Guid.CreateVersion7();

        var role = OrganisationRole.Own(" org_admin ", unique);

        Assert.Equal(($"custom_{unique:N}", "org_admin", null, false), (role.Code, role.Name, role.TemplateRoleId, role.IsProtected));
    }

    [Theory]
    [InlineData("  ")]
    [InlineData("a\u0007b")]
    [InlineData("123456789012345678901234567890123456789012345678901")]
    public void ARoleNeedsAShortPlainName(string name) =>
        Assert.Throws<ArgumentException>(() => OrganisationRole.Own(name, Guid.CreateVersion7()));

    [Fact]
    public void TheOrganisationAdminRoleCannotBeDisabledAndOthersCan()
    {
        var own = OrganisationRole.Own("Yard", Guid.CreateVersion7());
        own.Disable();

        Assert.Equal(OrganisationRoleStatus.Disabled, own.Status);
        Assert.Throws<InvalidOperationException>(OrganisationRole.CopyOf(_orgAdmin).Disable);
    }

    [Fact]
    public void ASharedOrganisationsCopiesCannotBeChangedButItsOwnRolesCan()
    {
        Assert.Throws<DemoAccountRestrictedException>(() => DemoAccountRules.EnsureMayChangeRole(OrganisationRole.CopyOf(_orgAdmin), organisationHasSharedAccounts: true));
        DemoAccountRules.EnsureMayChangeRole(OrganisationRole.CopyOf(_orgAdmin), organisationHasSharedAccounts: false);
        DemoAccountRules.EnsureMayChangeRole(OrganisationRole.Own("Yard", Guid.CreateVersion7()), organisationHasSharedAccounts: true);
    }

    [Fact]
    public void APlatformUserCanHaveAPlatformRole() =>
        Assert.Equal(_superAdmin.Id, new PlatformUserRole(Guid.CreateVersion7(), _superAdmin).RoleId);

    [Fact]
    public void APlatformUserCannotHaveAnOrganisationRole() =>
        Assert.Throws<InvalidOperationException>(() => new PlatformUserRole(Guid.CreateVersion7(), _orgAdmin));
}
