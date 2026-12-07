using FleetCheck.Domain.Logs;
using FleetCheck.Domain.Tenants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FleetCheck.Infrastructure.Persistence.Configurations;

internal sealed class AuditLogEntryConfiguration : IEntityTypeConfiguration<AuditLogEntry>
{
    public void Configure(EntityTypeBuilder<AuditLogEntry> builder)
    {
        builder.ToTable("audit_log", t => AuditLogColumns.CheckConstraints(t, "audit_log"));
        builder.HasOne<Tenant>().WithMany().HasForeignKey(e => e.TenantId);
        AuditLogColumns.Configure(builder);

        // The field rows' composite foreign key points here, so a field row cannot belong to another
        // organisation's audit row (docs/database.md, tenant-owned tables).
        builder.HasAlternateKey(e => new { e.TenantId, e.Id });
        builder.HasMany(e => e.Fields).WithOne()
            .HasForeignKey(f => new { f.TenantId, f.AuditLogId })
            .HasPrincipalKey(e => new { e.TenantId, e.Id });
        builder.Navigation(e => e.Fields).HasField("_fields");

        // An organisation's log by time (FR-L5), and one entity's history.
        builder.HasIndex(e => new { e.TenantId, e.OccurredAt });
        builder.HasIndex(e => new { e.TenantId, e.EntityType, e.EntityId });
    }
}

internal sealed class AuditLogFieldConfiguration : IEntityTypeConfiguration<AuditLogField>
{
    public void Configure(EntityTypeBuilder<AuditLogField> builder)
    {
        builder.ToTable("audit_log_field", t => AuditLogColumns.FieldCheckConstraints(t, "audit_log_field"));
        builder.HasOne<Tenant>().WithMany().HasForeignKey(f => f.TenantId);
        AuditLogColumns.ConfigureField(builder);
        builder.HasIndex(f => new { f.TenantId, f.AuditLogId });
    }
}

internal sealed class PlatformAuditLogEntryConfiguration : IEntityTypeConfiguration<PlatformAuditLogEntry>
{
    public void Configure(EntityTypeBuilder<PlatformAuditLogEntry> builder)
    {
        builder.ToTable("platform_audit_log", t => AuditLogColumns.CheckConstraints(t, "platform_audit_log"));
        AuditLogColumns.Configure(builder);
        builder.HasMany(e => e.Fields).WithOne().HasForeignKey(f => f.PlatformAuditLogId);
        builder.Navigation(e => e.Fields).HasField("_fields");

        builder.HasIndex(e => e.OccurredAt);
        builder.HasIndex(e => new { e.EntityType, e.EntityId });
    }
}

internal sealed class PlatformAuditLogFieldConfiguration : IEntityTypeConfiguration<PlatformAuditLogField>
{
    public void Configure(EntityTypeBuilder<PlatformAuditLogField> builder)
    {
        builder.ToTable("platform_audit_log_field", t => AuditLogColumns.FieldCheckConstraints(t, "platform_audit_log_field"));
        AuditLogColumns.ConfigureField(builder);
        builder.HasIndex(f => f.PlatformAuditLogId);
    }
}

/// <summary>The columns and checks the two audit tables, and the two field tables, share.</summary>
internal static class AuditLogColumns
{
    public static void Configure<T>(EntityTypeBuilder<T> builder) where T : AuditLogEntryBase
    {
        builder.Property(e => e.Action).HasConversion<string>();
        builder.Property(e => e.EntityType).IsRequired();

        // Nullable: no signed-in user (a background job or seed data). No foreign key, as for created_by and
        // updated_by: the actor is in app_user or platform_user (ActedByKind says which).
        builder.Property(e => e.ActedBy);

        // Nullable: exactly when ActedBy is (ck_..._acted_by).
        builder.Property(e => e.ActedByKind).HasConversion<string>();
    }

    public static void ConfigureField<T>(EntityTypeBuilder<T> builder) where T : AuditLogFieldBase
    {
        builder.Property(f => f.Field).IsRequired();

        // Nullable: no value on that side (a create has no old value, a delete no new one), a field that held
        // NULL, or a hidden field, which never holds a value (ValuesHidden).
        builder.Property(f => f.OldValue);
        builder.Property(f => f.NewValue);
    }

    public static void CheckConstraints<T>(TableBuilder<T> table, string name) where T : class
    {
        table.HasCheckConstraint($"ck_{name}_action", EnumCheck.Sql<AuditAction>("action"));

        // "IS NOT NULL" in both branches: "NULL IN (...)" is NULL, which a check constraint lets through.
        table.HasCheckConstraint(
            $"ck_{name}_acted_by",
            $"(acted_by IS NULL AND acted_by_kind IS NULL) OR (acted_by IS NOT NULL AND acted_by_kind IS NOT NULL AND {EnumCheck.Sql<ActorKind>("acted_by_kind")})");
    }

    // A hidden field holds no value on either side (SPEC FR-L1).
    public static void FieldCheckConstraints<T>(TableBuilder<T> table, string name) where T : class =>
        table.HasCheckConstraint($"ck_{name}_values_hidden", "NOT values_hidden OR (old_value IS NULL AND new_value IS NULL)");
}
