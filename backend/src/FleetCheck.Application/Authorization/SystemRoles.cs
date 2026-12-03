using FleetCheck.Domain.Authorization;
using static FleetCheck.Application.Authorization.Permissions;

namespace FleetCheck.Application.Authorization;

/// <summary>A system role and the permissions it grants.</summary>
public sealed record SystemRole(string Code, string Name, RoleScope Scope, IReadOnlyList<string> Permissions);

/// <summary>
/// The three system roles (SPEC 3.1) and what each may do, from the SPEC 3.3 menu table. Seeded by
/// migration and fixed in the demo release (SPEC 3.2); changing a grant here changes the next migration.
/// </summary>
public static class SystemRoles
{
    public const string SuperAdmin = "super_admin";
    public const string OrgAdmin = "org_admin";
    public const string OrgUser = "org_user";

    public static IReadOnlyList<SystemRole> All { get; } =
    [
        new(SuperAdmin, "Super Admin", RoleScope.Platform,
        [
            DashboardRead, TodoRead, TodoWrite, TenantManage, TelematicsProviderManage, PlatformLogRead,
            ClassDefaultManage, RuleRead, RuleWrite, AnnouncementRead, AnnouncementManage, ReportGenerate,
            PlatformUserManage, SystemSettingManage,
        ]),
        new(OrgAdmin, "Organisation Admin", RoleScope.Organisation,
        [
            DashboardRead, TodoRead, TodoWrite, VehicleRead, VehicleWrite, VehicleRecordWrite, DriverRead, DriverWrite,
            MaintenanceRead, MaintenanceWrite, CostRead, CostWrite, UsageRead, UsageWrite, DeviceManage, LogRead,
            ClassRead, ClassCustomise, RuleRead, AnnouncementRead, ReportGenerate, UserRead, UserWrite,
            TenantSettingManage,
        ]),
        new(OrgUser, "Organisation User", RoleScope.Organisation,
        [
            DashboardRead, TodoRead, TodoWrite, VehicleRead, VehicleRecordWrite, DriverRead, MaintenanceRead,
            MaintenanceWrite, CostRead, CostWrite, UsageRead, UsageWrite, ClassRead, RuleRead, AnnouncementRead,
            ReportGenerate,
        ]),
    ];
}
