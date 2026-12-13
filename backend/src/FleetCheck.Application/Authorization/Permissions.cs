using FleetCheck.Domain.Authorization;
using static FleetCheck.Domain.Authorization.RoleScope;

namespace FleetCheck.Application.Authorization;

/// <summary>A permission code, what it allows, and where the role editor shows it (specs/roles-and-permissions.md, 3.4).</summary>
/// <param name="Menu">The menu it belongs to: an entry's key in the front end's <c>menu.ts</c>.</param>
/// <param name="Scope">
/// <see cref="RoleScope.Organisation"/> when an organisation's role may hold it (the Super Admin may hold it too);
/// <see cref="RoleScope.Platform"/> when only a platform role may.
/// </param>
/// <param name="Requires">The view permission it is no use without; null for a view permission or one that stands alone.</param>
public sealed record PermissionDefinition(string Code, string Description, string Menu, RoleScope Scope, string? Requires = null);

/// <summary>
/// The permission catalogue (SPEC 3.2): one code per thing a role may do, derived from the SPEC 3.3 menu
/// table. Each code is an authorization policy of the same name, so an endpoint names one with
/// <c>[Authorize(Policy = Permissions.VehicleWrite)]</c>. Seeded into the <c>permission</c> table by
/// migration; a new code needs a migration and a seed ID (Infrastructure/Persistence/Seed/RbacSeed.cs).
/// </summary>
/// <remarks>
/// <para>
/// Limits within a code are applied by the feature, not by more codes. The Org User holds several of
/// the same codes as the Org Admin, with these limits from SPEC 3.3 (and FR-U3):
/// </para>
/// <list type="bullet">
/// <item><see cref="VehicleRecordWrite"/>: records and odometer readings only on vehicles assigned to
/// the driver linked to them (specs/vehicles.md, "Drivers and assignments"). Other vehicles are read-only, and vehicle facts are never editable (no <see cref="VehicleWrite"/>).</item>
/// <item><see cref="MaintenanceWrite"/>, <see cref="CostWrite"/> and <see cref="UsageWrite"/>: only on
/// vehicles assigned to them, and only their own entries. They add entries and edit the ones they
/// created, within 7 days, never another user's (specs/maintenance-and-usage.md, "Vehicle log", task 2).</item>
/// <item><see cref="TodoRead"/>, <see cref="TodoWrite"/> and <see cref="DashboardRead"/> cover the whole organisation for
/// a role whose vehicle scope is <c>all</c>, otherwise the user's assigned vehicles. Without <see cref="VehicleWrite"/> a
/// user closes only the to-dos of those (specs/roles-and-permissions.md, 3.6).</item>
/// </list>
/// <para>
/// The policy only checks that the user holds the code. Each feature that uses one of these codes must
/// apply the limit itself and test it: an Org User is refused on an unassigned vehicle and on another
/// user's entry.
/// </para>
/// </remarks>
public static class Permissions
{
    public const string DashboardRead = "dashboard:read";
    public const string TodoRead = "todo:read";
    public const string TodoWrite = "todo:write";
    public const string TenantManage = "tenant:manage";
    public const string VehicleRead = "vehicle:read";
    public const string VehicleWrite = "vehicle:write";
    public const string VehicleRecordWrite = "vehicle_record:write";
    public const string VehicleAssign = "vehicle:assign";
    public const string VehicleReturn = "vehicle:return";
    public const string DriverRead = "driver:read";
    public const string DriverWrite = "driver:write";
    public const string MaintenanceRead = "maintenance:read";
    public const string MaintenanceWrite = "maintenance:write";
    public const string CostRead = "cost:read";
    public const string CostWrite = "cost:write";
    public const string UsageRead = "usage:read";
    public const string UsageWrite = "usage:write";
    public const string TelematicsProviderManage = "telematics_provider:manage";
    public const string DeviceManage = "device:manage";
    public const string PlatformLogRead = "platform_log:read";
    public const string LogRead = "log:read";
    public const string ClassDefaultManage = "class_default:manage";
    public const string ClassRead = "class:read";
    public const string ClassCustomise = "class:customise";
    public const string RuleRead = "rule:read";
    public const string RuleWrite = "rule:write";
    public const string AnnouncementRead = "announcement:read";
    public const string AnnouncementManage = "announcement:manage";
    public const string ReportGenerate = "report:generate";
    public const string PlatformUserManage = "platform_user:manage";
    public const string UserRead = "user:read";
    public const string UserWrite = "user:write";
    public const string RoleRead = "role:read";
    public const string RoleWrite = "role:write";
    public const string RoleTemplateManage = "role_template:manage";
    public const string SystemSettingManage = "system_setting:manage";
    public const string TenantSettingManage = "tenant_setting:manage";

    /// <summary>The catalogue, grouped by menu in the sidebar's order (docs/design-system.md, section 5).</summary>
    public static IReadOnlyList<PermissionDefinition> All { get; } =
    [
        new(DashboardRead, "See the dashboard for the user's role", "dashboard", Organisation),
        new(TodoRead, "See to-do items", "todos", Organisation),
        new(TodoWrite, "Handle to-do items", "todos", Organisation, TodoRead),
        new(AnnouncementRead, "Read announcements", "announcements", Organisation),
        new(AnnouncementManage, "Create, publish and archive announcements", "announcements", Platform, AnnouncementRead),
        new(VehicleRead, "See vehicles and their compliance", "vehicles", Organisation),
        new(VehicleWrite, "Create, edit and archive vehicles, including vehicle facts", "vehicles", Organisation, VehicleRead),
        new(VehicleRecordWrite, "Add compliance records and odometer readings to vehicles", "vehicles", Organisation, VehicleRead),
        new(VehicleAssign, "Assign vehicles to drivers and end assignments", "vehicles", Organisation, VehicleRead),
        new(VehicleReturn, "Return a vehicle assigned to oneself", "vehicles", Organisation, VehicleRead),
        new(DriverRead, "See drivers", "drivers", Organisation),
        new(DriverWrite, "Create, edit and archive drivers", "drivers", Organisation, DriverRead),
        new(MaintenanceRead, "See maintenance records and schedules", "maintenance", Organisation),
        new(MaintenanceWrite, "Add and edit maintenance records", "maintenance", Organisation, MaintenanceRead),
        new(CostRead, "See costs", "costs", Organisation),
        new(CostWrite, "Add and edit costs", "costs", Organisation, CostRead),
        new(UsageRead, "See vehicle usage history", "usage", Organisation),
        new(UsageWrite, "Add and edit usage records", "usage", Organisation, UsageRead),
        new(ClassRead, "See the organisation's vehicle classes", "classes", Organisation),
        new(ClassCustomise, "Customise the organisation's vehicle classes", "classes", Organisation, ClassRead),
        new(ClassDefaultManage, "Manage the default vehicle classes", "classes", Platform),
        new(RuleRead, "See compliance rule packs", "rules", Organisation),
        new(RuleWrite, "Edit compliance rule packs", "rules", Platform, RuleRead),
        new(ReportGenerate, "Generate reports", "reports", Organisation),
        new(DeviceManage, "Manage the organisation's telematics devices and link them to vehicles", "telematics", Organisation),
        new(TelematicsProviderManage, "Manage telematics providers and integration settings", "telematics", Platform),
        new(TenantManage, "Manage organisations and subscriptions", "tenants", Platform),
        new(UserRead, "See the organisation's users", "users", Organisation),
        new(UserWrite, "Create and edit the organisation's users and their roles", "users", Organisation, UserRead),
        new(PlatformUserManage, "Manage platform users", "users", Platform),
        new(RoleRead, "See the organisation's roles", "roles", Organisation),
        new(RoleWrite, "Create and edit the organisation's roles", "roles", Organisation, RoleRead),
        new(RoleTemplateManage, "Edit the role templates of new organisations", "roles", Platform),
        new(LogRead, "See the organisation's logs", "logs", Organisation),
        new(PlatformLogRead, "See all system logs", "logs", Platform),
        new(TenantSettingManage, "Manage the organisation's settings", "settings", Organisation),
        new(SystemSettingManage, "Manage the data dictionary and system parameters", "settings", Platform),
    ];

    /// <summary>The definition of each code.</summary>
    public static IReadOnlyDictionary<string, PermissionDefinition> ByCode { get; } = All.ToDictionary(p => p.Code, StringComparer.Ordinal);
}
