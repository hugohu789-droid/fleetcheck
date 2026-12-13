using FleetCheck.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace FleetCheck.Architecture.Tests.Model;

/// <summary>
/// SPEC FR-L1, read from the EF Core model: which entities the audit log records, and that no hash or secret
/// column has its values recorded.
/// </summary>
public class AuditLogModelTests
{
    // The tables the audit log records. A new entity lands on this list or the next on purpose: the test fails
    // until it does (SPEC FR-L1, business data).
    private static readonly string[] _audited =
    [
        "app_user", "attachment", "compliance_record", "driver", "log_entry", "odometer_reading", "organisation_role", "organisation_role_permission", "permission", "platform_user", "platform_user_role", "role",
        "role_permission", "tenant", "todo", "user_role", "vehicle", "vehicle_assignment",
    ];

    // The exceptions (AuditPolicy): the log tables themselves, refresh tokens (sessions, which the security log
    // covers), and due items (calculated from audited rows, never entered).
    private static readonly string[] _notAudited =
    [
        "audit_log", "audit_log_field", "due_item", "platform_audit_log", "platform_audit_log_field",
        "platform_refresh_token", "platform_security_log", "refresh_token", "security_log",
    ];

    // Words in a column name that suggest a secret. A column with one is marked hidden (IsAuditHidden), or listed in
    // _reviewedNotSecret with the reason its values may be recorded.
    private static readonly string[] _secretWords = ["hash", "token", "secret", "password", "key"];

    // Columns whose name has one of those words but whose values are not secret. Entries are "table.column": reason.
    private static readonly Dictionary<string, string> _reviewedNotSecret = new()
    {
        ["app_user.must_change_password"] = "A true or false flag (FR-A1, FR-T5): whether the user still has a temporary password, never the password.",
    };

    [Fact]
    public void EveryEntityIsEitherAuditedOrOnTheListOfExceptions()
    {
        var tables = EfModel.EntityTypes.ToDictionary(e => e.GetTableName()!, e => AuditPolicy.IsAudited(e.ClrType)); // Every entity is mapped to a table.

        Assert.Equal(_audited, tables.Where(t => t.Value).Select(t => t.Key).Order(StringComparer.Ordinal));
        Assert.Equal(_notAudited, tables.Where(t => !t.Value).Select(t => t.Key).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void EveryHashOrSecretLikeColumnIsHiddenFromTheAuditLog()
    {
        // Every entity, the excluded ones included, so the rule has no exception that a later change to the list
        // of exceptions could open.
        var violations = EfModel.EntityTypes
            .SelectMany(e => e.GetProperties())
            .Where(p => !p.IsAuditHidden())
            .Select(EfModel.ColumnName)
            .Where(c => _secretWords.Any(w => c.Split('.')[1].Contains(w, StringComparison.Ordinal)))
            .Where(c => !_reviewedNotSecret.ContainsKey(c))
            .ToList();

        Assert.True(violations.Count == 0, "Columns that look secret and are not marked IsAuditHidden (SPEC FR-L1):\n  " + string.Join("\n  ", violations));
    }

    [Fact]
    public void TheHiddenColumnsAreExactlyThePasswordAndTokenHashes()
    {
        var hidden = EfModel.EntityTypes
            .SelectMany(e => e.GetProperties())
            .Where(p => p.IsAuditHidden())
            .Select(EfModel.ColumnName)
            .Order(StringComparer.Ordinal);

        Assert.Equal(
            ["app_user.password_hash", "platform_refresh_token.token_hash", "platform_user.password_hash", "refresh_token.token_hash"],
            hidden);
    }

    [Fact]
    public void EveryEntryOnTheReviewedNotSecretListIsAColumn()
    {
        var columns = EfModel.EntityTypes.SelectMany(e => e.GetProperties()).Select(EfModel.ColumnName).ToHashSet();

        Assert.All(_reviewedNotSecret.Keys, c => Assert.Contains(c, columns));
    }

    [Fact]
    public void EveryEnumIsStoredAsItsName()
    {
        // The audit log records the stored value, so an enum's row shows its name only if it is stored as text
        // (docs/database.md, Types).
        var violations = EfModel.EntityTypes
            .SelectMany(e => e.GetProperties())
            .Where(p => (Nullable.GetUnderlyingType(p.ClrType) ?? p.ClrType).IsEnum)
            .Where(p => p.GetTypeMapping().Converter?.ProviderClrType != typeof(string))
            .Select(EfModel.ColumnName)
            .ToList();

        Assert.True(violations.Count == 0, "Enums not stored as text:\n  " + string.Join("\n  ", violations));
    }
}
