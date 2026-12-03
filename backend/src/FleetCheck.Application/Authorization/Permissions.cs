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
/// Limits within a code are applied by the feature, not by more codes: an Org User's
/// <see cref="VehicleRecordWrite"/> covers only the vehicles assigned to them (FR-U3), and "my
/// dashboard" versus "organisation dashboard" is the same <see cref="DashboardRead"/>.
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
