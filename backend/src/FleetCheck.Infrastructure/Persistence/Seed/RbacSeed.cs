using FleetCheck.Application.Authorization;

namespace FleetCheck.Infrastructure.Persistence.Seed;

/// <summary>
/// Fixed keys for the system reference data seeded by migration (docs/database.md, Seed data): the
/// permissions, the system roles and their grants (SPEC 3.2). The codes and grants come from
/// Application/Authorization; only the keys are here. Keys must never change once merged, because
/// migrations and other rows refer to them, so each was generated once as a UUID v7 and written down.
/// </summary>
/// <remarks>
/// A new permission code or grant needs a key here; building the model throws if one is missing, so
/// every test fails until it is added.
/// </remarks>
internal static class RbacSeed
{
    // When the seeded rows were first written; their audit columns (created_at, updated_at) carry it.
    public static readonly DateTimeOffset SeededAt = new(2026, 12, 3, 0, 0, 0, TimeSpan.Zero);

    private static readonly Dictionary<string, Guid> _permissionIds = new(StringComparer.Ordinal)
    {
        ["dashboard:read"] = new("01a23b86-f2ac-7ba5-b637-1bcfbe0673b7"),
        ["todo:read"] = new("01a23b86-f2ac-7e22-be6f-0360017c09c5"),
        ["todo:write"] = new("01a23b86-f2ac-75c2-aef0-0ad8094f1cf1"),
        ["tenant:manage"] = new("01a23b86-f2ac-7518-8e7e-5fbf127f844e"),
        ["vehicle:read"] = new("01a23b86-f2ac-70f7-86e2-2f62b60027fa"),
        ["vehicle:write"] = new("01a23b86-f2ac-7e2c-95f9-5a2e92eff39c"),
        ["vehicle_record:write"] = new("01a23b86-f2ac-7521-b09b-0b1c47b002ae"),
        ["driver:read"] = new("01a23b86-f2ac-7f07-90c2-5848b67d06ca"),
        ["driver:write"] = new("01a23b86-f2ac-7911-b3ba-238302343bdd"),
        ["maintenance:read"] = new("01a23b86-f2ac-78f6-8336-99adc345499c"),
        ["maintenance:write"] = new("01a23b86-f2ac-70b8-ae6c-b6661f85583d"),
        ["cost:read"] = new("01a23b86-f2ac-7e31-9d1b-55055b3c8dcc"),
        ["cost:write"] = new("01a23b86-f2ac-7944-98aa-7e34e61a0cbd"),
        ["usage:read"] = new("01a23b86-f2ac-717e-9597-ac99844ad855"),
        ["usage:write"] = new("01a23b86-f2ac-705e-87ff-1ca7cd2fe5c4"),
        ["telematics_provider:manage"] = new("01a23b86-f2ac-79ad-9f40-ec186eebc217"),
        ["device:manage"] = new("01a23b86-f2ac-7f35-ac01-e45f5aa465a9"),
        ["platform_log:read"] = new("01a23b86-f2ac-7042-b35f-13814d2ef29f"),
        ["log:read"] = new("01a23b86-f2ac-7deb-bf86-cd25b92c46b4"),
        ["class_default:manage"] = new("01a23b86-f2ac-79a6-a01b-515fb9922319"),
        ["class:read"] = new("01a23b86-f2ac-73ed-a83d-8feaa46d1fe7"),
        ["class:customise"] = new("01a23b86-f2ac-7a5d-85d1-fdc08119e6c1"),
        ["rule:read"] = new("01a23b86-f2ac-77bf-9259-4386d3f88a46"),
        ["rule:write"] = new("01a23b86-f2ac-732f-912a-c9fc935fd431"),
        ["announcement:read"] = new("01a23b86-f2ac-788b-8053-bc52e12b3189"),
        ["announcement:manage"] = new("01a23b86-f2ac-7ffd-804a-abc61ae8d5a8"),
        ["report:generate"] = new("01a23b86-f2ac-76a1-b41c-a1923e00f0bd"),
        ["platform_user:manage"] = new("01a23b86-f2ac-744b-a540-f3161363e89c"),
        ["user:read"] = new("01a23b86-f2ac-7b3c-a282-706553586fc8"),
        ["user:write"] = new("01a23b86-f2ac-7777-abfb-ee2fb211b024"),
        ["system_setting:manage"] = new("01a23b86-f2ac-7893-b6ba-1932efe94314"),
        ["tenant_setting:manage"] = new("01a23b86-f2ac-79c1-af78-0e8c1131a29b"),
        ["vehicle:assign"] = new("01a26b79-e05d-7cae-9ba6-ae2837689877"),
        ["role:read"] = new("01a26b79-e05d-7ef0-9863-0d513cbee123"),
        ["role:write"] = new("01a26b79-e05d-738c-bb6e-1b606d57c197"),
        ["role_template:manage"] = new("01a26b79-e05d-76fa-b58a-35a2e349b0a8"),
        ["vehicle:return"] = new("01a26e9e-e9c1-7d2e-826c-661a835154c3"),
    };

    private static readonly Dictionary<string, Guid> _roleIds = new(StringComparer.Ordinal)
    {
        ["super_admin"] = new("01a23b86-f2ac-71b7-8411-ff46dfb8b1d9"),
        ["org_admin"] = new("01a23b86-f2ac-71a9-977f-13e72ed929fc"),
        ["org_user"] = new("01a23b86-f2ac-7def-b292-c8b84518faa1"),
        ["fleet_manager"] = new("01a26b79-e05d-74ae-9741-ed091be2dcf8"),
        ["compliance_auditor"] = new("01a26b79-e05d-72c8-844a-ba23e6ae8e82"),
        ["driver"] = new("01a26dba-56f1-73a5-a47e-3580f7fb2aa4"),
    };

    private static readonly Dictionary<(string Role, string Permission), Guid> _grantIds = new()
    {
        [("super_admin", "dashboard:read")] = new("01a23b86-f2ac-7163-8255-945a4c829c0f"),
        [("super_admin", "todo:read")] = new("01a23b86-f2ac-7ad3-a06a-c0c98a0f3560"),
        [("super_admin", "todo:write")] = new("01a23b86-f2ac-7519-84f6-d735075316d2"),
        [("super_admin", "tenant:manage")] = new("01a23b86-f2ac-72a7-b75a-20970c4542f5"),
        [("super_admin", "telematics_provider:manage")] = new("01a23b86-f2ac-7eb6-aec9-ba8817380307"),
        [("super_admin", "platform_log:read")] = new("01a23b86-f2ac-7915-8faa-f8d791efe1ae"),
        [("super_admin", "class_default:manage")] = new("01a23b86-f2ac-7030-98c7-6c1425138254"),
        [("super_admin", "rule:read")] = new("01a23b86-f2ac-7bc6-ac0d-559828eaef7d"),
        [("super_admin", "rule:write")] = new("01a23b86-f2ac-7978-bc33-d124cfc5f7a6"),
        [("super_admin", "announcement:read")] = new("01a23b86-f2ac-7343-9732-46f35443e967"),
        [("super_admin", "announcement:manage")] = new("01a23b86-f2ac-7235-8e4e-0d251556188d"),
        [("super_admin", "report:generate")] = new("01a23b86-f2ac-7e4c-bcda-f8d41dc8435a"),
        [("super_admin", "platform_user:manage")] = new("01a23b86-f2ac-784c-967c-d7dd99e33f77"),
        [("super_admin", "system_setting:manage")] = new("01a23b86-f2ac-75b8-a49a-a64ed53f0011"),
        [("org_admin", "dashboard:read")] = new("01a23b86-f2ac-76dc-8ee5-16b766409124"),
        [("org_admin", "todo:read")] = new("01a23b86-f2ac-7ff4-b05d-2183d89e28f0"),
        [("org_admin", "todo:write")] = new("01a23b86-f2ac-713c-ad53-78c5cf7cff34"),
        [("org_admin", "vehicle:read")] = new("01a23b86-f2ac-704d-93d5-ba85f1059c1c"),
        [("org_admin", "vehicle:write")] = new("01a23b86-f2ac-771c-bf66-0ae3bf177881"),
        [("org_admin", "vehicle_record:write")] = new("01a23b86-f2ad-7b1d-b00d-346a27b7bc0a"),
        [("org_admin", "driver:read")] = new("01a23b86-f2ad-759c-8648-ef54e86799c3"),
        [("org_admin", "driver:write")] = new("01a23b86-f2ad-7503-a62e-a4493f0037dc"),
        [("org_admin", "maintenance:read")] = new("01a23b86-f2ad-7f21-87ad-fd25324bdbc9"),
        [("org_admin", "maintenance:write")] = new("01a23b86-f2ad-7bd8-8538-a141fef55854"),
        [("org_admin", "cost:read")] = new("01a23b86-f2ad-70c2-ba17-27fcb8c68417"),
        [("org_admin", "cost:write")] = new("01a23b86-f2ad-72b1-97a1-9c097a5816e2"),
        [("org_admin", "usage:read")] = new("01a23b86-f2ad-7552-891f-6e8da6cf0e40"),
        [("org_admin", "usage:write")] = new("01a23b86-f2ad-7ccf-809f-154c389794aa"),
        [("org_admin", "device:manage")] = new("01a23b86-f2ad-79a9-bc9c-121014228d01"),
        [("org_admin", "log:read")] = new("01a23b86-f2ad-7957-a2d0-a4c3407f805b"),
        [("org_admin", "class:read")] = new("01a23b86-f2ad-72f9-82c0-fa6cc7d4080d"),
        [("org_admin", "class:customise")] = new("01a23b86-f2ad-7ce0-864f-4edff570b55e"),
        [("org_admin", "rule:read")] = new("01a23b86-f2ad-7c96-a582-2c495ac458ae"),
        [("org_admin", "announcement:read")] = new("01a23b86-f2ad-7a41-94de-8672454dc0fe"),
        [("org_admin", "report:generate")] = new("01a23b86-f2ad-7cf8-bbfb-42325c04083b"),
        [("org_admin", "user:read")] = new("01a23b86-f2ad-7379-81df-510a7c3b2137"),
        [("org_admin", "user:write")] = new("01a23b86-f2ad-72bf-a12c-5913ca2fb28b"),
        [("org_admin", "tenant_setting:manage")] = new("01a23b86-f2ad-7892-8c66-defdbc375bd4"),
        [("org_user", "dashboard:read")] = new("01a23b86-f2ad-7807-bbbf-9190d29af9d2"),
        [("org_user", "todo:read")] = new("01a23b86-f2ad-7d63-8cd9-d0249a3f9d0a"),
        [("org_user", "todo:write")] = new("01a23b86-f2ad-7cd7-8db7-9e381b1ac509"),
        [("org_user", "vehicle:read")] = new("01a23b86-f2ad-7232-8d18-5de2aab72e3c"),
        [("org_user", "vehicle_record:write")] = new("01a23b86-f2ad-7ebe-942e-12f06e745c27"),
        [("org_user", "maintenance:read")] = new("01a23b86-f2ad-7192-a4bc-6e46c39862fe"),
        [("org_user", "maintenance:write")] = new("01a23b86-f2ad-76b9-9637-f79fe3014909"),
        [("org_user", "cost:read")] = new("01a23b86-f2ad-7764-8065-a8920209956f"),
        [("org_user", "cost:write")] = new("01a23b86-f2ad-7891-a7f9-42ff95d18330"),
        [("org_user", "usage:read")] = new("01a23b86-f2ad-7ad7-9173-9a65ff33ed1a"),
        [("org_user", "usage:write")] = new("01a23b86-f2ad-7110-aa52-b679dade2424"),
        [("org_user", "class:read")] = new("01a23b86-f2ad-704e-9bed-6a9e95359e6a"),
        [("org_user", "rule:read")] = new("01a23b86-f2ad-7fd5-9dfa-6d9811325d9a"),
        [("org_user", "announcement:read")] = new("01a23b86-f2ad-7dca-b0a7-7c9bb88d05ce"),
        [("org_user", "report:generate")] = new("01a23b86-f2ad-754b-a5c7-b2f7dcea0e1c"),
        [("super_admin", "role_template:manage")] = new("01a26b79-e05d-764b-9347-ac72c92bda34"),
        [("org_admin", "vehicle:assign")] = new("01a26b79-e05d-7b54-a4ba-53d01953dec7"),
        [("org_admin", "role:read")] = new("01a26b79-e05d-7343-8294-2c3bc0e1cfe8"),
        [("org_admin", "role:write")] = new("01a26b79-e05d-7759-bc6f-39d8bf4e7afb"),
        [("fleet_manager", "dashboard:read")] = new("01a26b79-e05d-7ead-ba94-3f4cff641e5c"),
        [("fleet_manager", "todo:read")] = new("01a26b79-e05d-797c-838f-9158123f84d1"),
        [("fleet_manager", "todo:write")] = new("01a26b79-e05d-7cfd-90e4-4e0932ea0ef7"),
        [("fleet_manager", "vehicle:read")] = new("01a26b79-e05d-72e3-b620-0755da075176"),
        [("fleet_manager", "vehicle:write")] = new("01a26b79-e05d-7731-88d0-5e06ea923929"),
        [("fleet_manager", "vehicle_record:write")] = new("01a26b79-e05d-72d3-b4b4-1cd6ce25d570"),
        [("fleet_manager", "vehicle:assign")] = new("01a26b79-e05d-7918-abc8-9002633c0f77"),
        [("fleet_manager", "driver:read")] = new("01a26b79-e05d-7553-93e2-8d095c84b81e"),
        [("fleet_manager", "driver:write")] = new("01a26b79-e05d-7fd1-8c4c-92788dec3f72"),
        [("fleet_manager", "maintenance:read")] = new("01a26b79-e05d-7a96-8722-fa9346e9ef51"),
        [("fleet_manager", "maintenance:write")] = new("01a26b79-e05d-7c83-9791-ee2411bc1bfc"),
        [("fleet_manager", "cost:read")] = new("01a26b79-e05d-7570-8087-70b72a8e8f29"),
        [("fleet_manager", "cost:write")] = new("01a26b79-e05d-75a1-b34b-6ef1c7c80d77"),
        [("fleet_manager", "usage:read")] = new("01a26b79-e05d-7cfb-9fd5-210e36a01c7c"),
        [("fleet_manager", "usage:write")] = new("01a26b79-e05d-778f-b587-0dc12e250b1f"),
        [("fleet_manager", "class:read")] = new("01a26b79-e05d-7f16-9474-125d95c5bedb"),
        [("fleet_manager", "rule:read")] = new("01a26b79-e05d-7da0-b528-febfb7268546"),
        [("fleet_manager", "announcement:read")] = new("01a26b79-e05d-7ff5-936f-2d8e17a2ea3e"),
        [("fleet_manager", "report:generate")] = new("01a26b79-e05d-79f7-b033-f578424eeea8"),
        [("compliance_auditor", "dashboard:read")] = new("01a26b79-e05d-788b-a6c3-caf6b410cdee"),
        [("compliance_auditor", "todo:read")] = new("01a26b79-e05d-78ac-a061-ba80135ce770"),
        [("compliance_auditor", "vehicle:read")] = new("01a26b79-e05d-74cb-9133-f5bdec14eed6"),
        [("compliance_auditor", "driver:read")] = new("01a26b79-e05d-7a23-8215-e63673cf7f80"),
        [("compliance_auditor", "maintenance:read")] = new("01a26b79-e05d-746e-b19c-e512a67a2b87"),
        [("compliance_auditor", "cost:read")] = new("01a26b79-e05d-79d6-8bd0-a18b61b500f9"),
        [("compliance_auditor", "usage:read")] = new("01a26b79-e05d-71f6-a115-d1001565ba70"),
        [("compliance_auditor", "log:read")] = new("01a26b79-e05d-74a6-bbf0-6e6898c2c4ab"),
        [("compliance_auditor", "class:read")] = new("01a26b79-e05d-7532-9160-2a9e85329d3e"),
        [("compliance_auditor", "rule:read")] = new("01a26b79-e05d-76bc-aabf-7d2a24acb18f"),
        [("compliance_auditor", "announcement:read")] = new("01a26b79-e05d-788c-acd4-3736f5a60dad"),
        [("compliance_auditor", "report:generate")] = new("01a26b79-e05d-7060-aebc-31333e466f95"),
        [("compliance_auditor", "user:read")] = new("01a26b79-e05d-7da4-a98f-d6c7f149b6a6"),
        [("compliance_auditor", "role:read")] = new("01a26b79-e05d-7d32-8c6b-aa5528580cba"),
        [("driver", "dashboard:read")] = new("01a26dba-56f1-7e35-8f61-a2bcd0bb3f20"),
        [("driver", "todo:read")] = new("01a26dba-56f1-708b-ad23-1772da48b2bd"),
        [("driver", "todo:write")] = new("01a26dba-56f1-7ddf-b79f-17d723886822"),
        [("driver", "vehicle:read")] = new("01a26dba-56f1-7012-9f7d-2ec4855c8608"),
        [("driver", "vehicle_record:write")] = new("01a26dba-56f1-750d-9a1e-93f2dfec6ed4"),
        [("org_admin", "vehicle:return")] = new("01a26e9e-e9c1-7cd2-8cb0-599613940ed6"),
        [("org_user", "vehicle:return")] = new("01a26e9e-e9c1-7d6d-bc6d-26c2298831eb"),
        [("driver", "vehicle:return")] = new("01a26e9e-e9c1-7b84-8089-d398748490c6"),
        [("driver", "maintenance:read")] = new("01a26f36-e9b0-7dd7-a5bd-eb0d387d9ebe"),
        [("driver", "maintenance:write")] = new("01a26f36-e9b0-7d5c-b324-6f04b9a0877d"),
        [("driver", "cost:read")] = new("01a26f36-e9b0-76bb-8c8d-96f8a194d61d"),
        [("driver", "cost:write")] = new("01a26f36-e9b0-7ab2-9906-ae34dc0a2442"),
    };

    public static Guid PermissionId(string code) =>
        _permissionIds.TryGetValue(code, out var id) ? id : throw MissingKey($"permission {code}");

    public static Guid RoleId(string code) =>
        _roleIds.TryGetValue(code, out var id) ? id : throw MissingKey($"role {code}");

    public static Guid GrantId(string role, string permission) =>
        _grantIds.TryGetValue((role, permission), out var id) ? id : throw MissingKey($"grant {role} -> {permission}");

    /// <summary>Every grant of every system role, with its key.</summary>
    public static IEnumerable<(Guid Id, Guid RoleId, Guid PermissionId)> Grants() =>
        SystemRoles.All.SelectMany(role => role.Permissions.Select(permission =>
            (GrantId(role.Code, permission), RoleId(role.Code), PermissionId(permission))));

    private static InvalidOperationException MissingKey(string what) =>
        new($"No seed key for {what}. Add one to Infrastructure/Persistence/Seed/RbacSeed.cs (a new UUID v7) and add a migration.");
}
