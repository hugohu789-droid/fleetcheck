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

        var assignment = new UserRole(userId, _orgAdmin);

        Assert.Equal(userId, assignment.AppUserId);
        Assert.Equal(_orgAdmin.Id, assignment.RoleId);
    }

    [Fact]
    public void AnOrganisationUserCannotHaveAPlatformRole() =>
        Assert.Throws<InvalidOperationException>(() => new UserRole(Guid.CreateVersion7(), _superAdmin));

    [Fact]
    public void APlatformUserCanHaveAPlatformRole() =>
        Assert.Equal(_superAdmin.Id, new PlatformUserRole(Guid.CreateVersion7(), _superAdmin).RoleId);

    [Fact]
    public void APlatformUserCannotHaveAnOrganisationRole() =>
        Assert.Throws<InvalidOperationException>(() => new PlatformUserRole(Guid.CreateVersion7(), _orgAdmin));
}
