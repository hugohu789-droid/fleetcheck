namespace FleetCheck.Application.Authorization;

/// <summary>A permission code and what it allows.</summary>
public sealed record PermissionDefinition(string Code, string Description);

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
/// them. Other vehicles are read-only, and vehicle facts are never editable (no <see cref="VehicleWrite"/>).</item>
/// <item><see cref="MaintenanceWrite"/>, <see cref="CostWrite"/> and <see cref="UsageWrite"/>: only on
/// vehicles assigned to them, and only their own entries. They add entries and edit the ones they
/// created, never another user's.</item>
/// <item><see cref="TodoRead"/> and <see cref="TodoWrite"/>: their own to-dos, not all the
/// organisation's.</item>
/// <item><see cref="DashboardRead"/>: "my dashboard", not the organisation dashboard.</item>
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
    public const string SystemSettingManage = "system_setting:manage";
    public const string TenantSettingManage = "tenant_setting:manage";

    public static IReadOnlyList<PermissionDefinition> All { get; } =
    [
        new(DashboardRead, "See the dashboard for the user's role"),
        new(TodoRead, "See to-do items"),
        new(TodoWrite, "Handle to-do items"),
        new(TenantManage, "Manage organisations and subscriptions"),
        new(VehicleRead, "See vehicles and their compliance"),
        new(VehicleWrite, "Create, edit and archive vehicles, including vehicle facts"),
        new(VehicleRecordWrite, "Add compliance records and odometer readings to vehicles"),
        new(DriverRead, "See drivers"),
        new(DriverWrite, "Create, edit and archive drivers"),
        new(MaintenanceRead, "See maintenance records and schedules"),
        new(MaintenanceWrite, "Add and edit maintenance records"),
        new(CostRead, "See costs"),
        new(CostWrite, "Add and edit costs"),
        new(UsageRead, "See vehicle usage history"),
        new(UsageWrite, "Add and edit usage records"),
        new(TelematicsProviderManage, "Manage telematics providers and integration settings"),
        new(DeviceManage, "Manage the organisation's telematics devices and link them to vehicles"),
        new(PlatformLogRead, "See all system logs"),
        new(LogRead, "See the organisation's logs"),
        new(ClassDefaultManage, "Manage the default vehicle classes"),
        new(ClassRead, "See the organisation's vehicle classes"),
        new(ClassCustomise, "Customise the organisation's vehicle classes"),
        new(RuleRead, "See compliance rule packs"),
        new(RuleWrite, "Edit compliance rule packs"),
        new(AnnouncementRead, "Read announcements"),
        new(AnnouncementManage, "Create, publish and archive announcements"),
        new(ReportGenerate, "Generate reports"),
        new(PlatformUserManage, "Manage platform users"),
        new(UserRead, "See the organisation's users"),
        new(UserWrite, "Create and edit the organisation's users and their roles"),
        new(SystemSettingManage, "Manage the data dictionary and system parameters"),
        new(TenantSettingManage, "Manage the organisation's settings"),
    ];
}
