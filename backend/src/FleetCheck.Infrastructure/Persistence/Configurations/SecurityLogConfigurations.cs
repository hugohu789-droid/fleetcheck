using FleetCheck.Domain.Logs;
using FleetCheck.Domain.Tenants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FleetCheck.Infrastructure.Persistence.Configurations;

internal sealed class SecurityLogEntryConfiguration : IEntityTypeConfiguration<SecurityLogEntry>
{
    public void Configure(EntityTypeBuilder<SecurityLogEntry> builder)
    {
        builder.ToTable("security_log", t => SecurityLogColumns.CheckConstraints(t, "security_log"));
        builder.HasOne<Tenant>().WithMany().HasForeignKey(e => e.TenantId);
        SecurityLogColumns.Configure(builder);

        // Nullable: no single account, a sign-in refusal before one is known. No foreign key to app_user
        // (docs/database.md, the user on a log row): a refusal can name an account with no row, and the insert
        // takes no lock on the user's row, so a refusal's timing does not depend on the account (SPEC FR-L2).
        builder.Property(e => e.AppUserId);

        // An organisation's log by time (FR-L5), and one user's events.
        builder.HasIndex(e => new { e.TenantId, e.OccurredAt });
        builder.HasIndex(e => new { e.TenantId, e.AppUserId });
    }
}

internal sealed class PlatformSecurityLogEntryConfiguration : IEntityTypeConfiguration<PlatformSecurityLogEntry>
{
    public void Configure(EntityTypeBuilder<PlatformSecurityLogEntry> builder)
    {
        builder.ToTable("platform_security_log", t => SecurityLogColumns.CheckConstraints(t, "platform_security_log"));
        SecurityLogColumns.Configure(builder);

        // Nullable: no account known (sign-in refusals before one is found, or an email in both tables). No
        // foreign key to platform_user, as for security_log.app_user_id.
        builder.Property(e => e.PlatformUserId);

        builder.HasIndex(e => e.OccurredAt);
        builder.HasIndex(e => e.PlatformUserId);
    }
}

/// <summary>The columns and checks <c>security_log</c> and <c>platform_security_log</c> share.</summary>
internal static class SecurityLogColumns
{
    public static void Configure<T>(EntityTypeBuilder<T> builder) where T : SecurityLogEntryBase
    {
        builder.Property(e => e.Event).HasConversion<string>();

        // Nullable: only a refusal has a reason (ck_..._reason pairs each reason with its event).
        builder.Property(e => e.Reason).HasConversion<string>();

        // Nullable: no address known (a request with no connection address, as in-process tests send).
        builder.Property(e => e.ClientIp);

        // Nullable: no User-Agent header, or nothing left of it once control characters are removed.
        builder.Property(e => e.UserAgent);
    }

    public static void CheckConstraints<T>(TableBuilder<T> table, string name) where T : class
    {
        table.HasCheckConstraint($"ck_{name}_event", EnumCheck.Sql<SecurityEventType>("event"));
        table.HasCheckConstraint($"ck_{name}_reason", ReasonSql());
    }

    // A refusal has one of its own reasons and any other event none, as SecurityEventReasons says. "reason IS NOT
    // NULL" is needed: "NULL IN (...)" is NULL, not false, and a check constraint lets NULL through.
    private static string ReasonSql()
    {
        var refusals = Enum.GetValues<SecurityEventType>().Where(t => SecurityEventReasons.For(t).Count > 0).ToList();
        var each = refusals.Select(t =>
            $"(event = '{t}' AND reason IS NOT NULL AND reason IN ({string.Join(", ", SecurityEventReasons.For(t).Select(r => $"'{r}'"))}))");
        var others = $"(event NOT IN ({string.Join(", ", refusals.Select(t => $"'{t}'"))}) AND reason IS NULL)";
        return string.Join(" OR ", each.Append(others));
    }
}
