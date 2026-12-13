using FleetCheck.Domain.Authorization;
using static FleetCheck.Application.Authorization.Permissions;

namespace FleetCheck.Application.Authorization;

/// <summary>A system role and the permissions it grants.</summary>
/// <param name="VehicleScope">For a template, what its copies start with; a platform role reaches no organisation's vehicles.</param>
public sealed record SystemRole(
    string Code, string Name, RoleScope Scope, IReadOnlyList<string> Permissions, VehicleScope VehicleScope = VehicleScope.All);

/// <summary>
/// The platform role (Super Admin) and the role templates (specs/roles-and-permissions.md, 3.4) as they are first seeded
/// by migration. Each organisation holds its own copies of the templates (<c>organisation_role</c>), which its Org Admin
/// edits; the Super Admin edits the templates. So this list says what a new database starts with, not what a role may do
/// now. Changing a grant here changes the next migration, which must allow for templates already edited.
/// </summary>
public static class SystemRoles
{
    public const string SuperAdmin = "super_admin";
    public const string OrgAdmin = Role.OrganisationAdminCode;
    public const string FleetManager = "fleet_manager";
    public const string ComplianceAuditor = "compliance_auditor";
    public const string OrgUser = "org_user";
    public const string Driver = "driver";

    public static IReadOnlyList<SystemRole> All { get; } =
    [
        new(SuperAdmin, "Super Admin", RoleScope.Platform,
        [
            DashboardRead, TodoRead, TodoWrite, TenantManage, TelematicsProviderManage, PlatformLogRead,
            ClassDefaultManage, RuleRead, RuleWrite, AnnouncementRead, AnnouncementManage, ReportGenerate,
            PlatformUserManage, RoleTemplateManage, SystemSettingManage,
        ]),
        new(OrgAdmin, "Organisation Admin", RoleScope.Organisation,
        [
            DashboardRead, TodoRead, TodoWrite, VehicleRead, VehicleWrite, VehicleRecordWrite, VehicleAssign, VehicleReturn, DriverRead, DriverWrite,
            MaintenanceRead, MaintenanceWrite, CostRead, CostWrite, UsageRead, UsageWrite, DeviceManage, LogRead,
            ClassRead, ClassCustomise, RuleRead, AnnouncementRead, ReportGenerate, UserRead, UserWrite,
            RoleRead, RoleWrite, TenantSettingManage,
        ]),
        new(FleetManager, "Fleet Manager", RoleScope.Organisation,
        [
            DashboardRead, TodoRead, TodoWrite, VehicleRead, VehicleWrite, VehicleRecordWrite, VehicleAssign, DriverRead, DriverWrite,
            MaintenanceRead, MaintenanceWrite, CostRead, CostWrite, UsageRead, UsageWrite, ClassRead, RuleRead,
            AnnouncementRead, ReportGenerate,
        ]),
        new(ComplianceAuditor, "Compliance Auditor", RoleScope.Organisation,
        [
            DashboardRead, TodoRead, VehicleRead, DriverRead, MaintenanceRead, CostRead, UsageRead, LogRead, ClassRead,
            RuleRead, AnnouncementRead, ReportGenerate, UserRead, RoleRead,
        ]),
        new(OrgUser, "Organisation User", RoleScope.Organisation,
        [
            DashboardRead, TodoRead, TodoWrite, VehicleRead, VehicleRecordWrite, VehicleReturn, MaintenanceRead,
            MaintenanceWrite, CostRead, CostWrite, UsageRead, UsageWrite, ClassRead, RuleRead, AnnouncementRead,
            ReportGenerate,
        ]),
        new(Driver, "Driver", RoleScope.Organisation,
            [
                DashboardRead, TodoRead, TodoWrite, VehicleRead, VehicleRecordWrite, VehicleReturn, MaintenanceRead,
                MaintenanceWrite, CostRead, CostWrite,
            ],
            VehicleScope.Assigned),
    ];
}
