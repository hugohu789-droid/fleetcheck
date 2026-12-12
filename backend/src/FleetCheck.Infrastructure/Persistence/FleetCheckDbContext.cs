using System.Reflection;
using FleetCheck.Application.Common;
using FleetCheck.Domain.Common;
using FleetCheck.Domain.Tenants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;

namespace FleetCheck.Infrastructure.Persistence;

/// <summary>EF Core context for the FleetCheck database.</summary>
/// <remarks>
/// Conventions (SPEC 8, CLAUDE.md): snake_case names (set where the context is registered), UUID keys,
/// the four audit columns and a row version on every entity, and the tenant query filter on every
/// tenant-owned entity (SPEC 7.1 rule 2).
/// </remarks>
public sealed class FleetCheckDbContext(DbContextOptions<FleetCheckDbContext> options, ICurrentTenant currentTenant)
    : DbContext(options)
{
    /// <summary>Name of the query filter that limits tenant-owned entities to the current tenant.</summary>
    public const string TenantFilter = "Tenant";

    private static readonly MethodInfo _applyTenantFilter =
        typeof(FleetCheckDbContext).GetMethod(nameof(ApplyTenantFilter), BindingFlags.NonPublic | BindingFlags.Instance)!; // Declared below.

    public DbSet<Tenant> Tenants => Set<Tenant>();

    // Read by the tenant filter each time a query runs: EF Core treats a property of the context in a
    // filter as a query parameter, so one cached query serves every tenant. With no current tenant it
    // throws, so a query on tenant data with no tenant fails instead of returning every organisation's
    // rows (SPEC 7.1 rule 4).
    private Guid CurrentTenantId => currentTenant.TenantId ?? throw new TenantContextMissingException();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // EF Core adds an index on every foreign key that no index starts with. On a tenant-owned table
        // that index would lead with the foreign key instead of tenant_id (docs/database.md), so every
        // index is declared in the entity's configuration instead; Architecture.Tests fails any foreign
        // key left without one.
        configurationBuilder.Conventions.Remove<ForeignKeyIndexConvention>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(FleetCheckDbContext).Assembly);
        modelBuilder.HasSequence<int>(Configurations.TenantConfiguration.CodeSequence);

        foreach (var entityType in modelBuilder.Model.GetEntityTypes()
                     .Where(t => typeof(Entity).IsAssignableFrom(t.ClrType)))
        {
            var entity = modelBuilder.Entity(entityType.ClrType);
            entity.Property(nameof(Entity.Id)).HasValueGenerator<UuidV7ValueGenerator>().ValueGeneratedOnAdd();

            entity.Property<DateTimeOffset>(AuditColumns.CreatedAt);
            entity.Property<DateTimeOffset>(AuditColumns.UpdatedAt);
            // Nullable: null when the row was written with nobody signed in (seeding, migrations, jobs).
            entity.Property<Guid?>(AuditColumns.CreatedBy);
            entity.Property<Guid?>(AuditColumns.UpdatedBy);

            // PostgreSQL's xmin system column changes on every update of the row, so it serves as the
            // row version without a column of our own (Npgsql maps a uint row version to xmin).
            entity.Property<uint>(AuditColumns.RowVersion).HasColumnName("xmin").IsRowVersion();

            if (typeof(ITenantOwned).IsAssignableFrom(entityType.ClrType))
            {
                _applyTenantFilter.MakeGenericMethod(entityType.ClrType).Invoke(this, [modelBuilder]);

                // Every UPDATE and DELETE then also matches tenant_id (WHERE id = @id AND tenant_id = @tenant),
                // so the database itself refuses a row of another organisation, whatever the entity in memory
                // claims. TenantOwnershipInterceptor checks the entity; this checks the stored row. Without
                // it, an entity built from another organisation's row ID, carrying the current tenant's ID and
                // that row's xmin, was written (docs/agent-log.md, 2026-12-03).
                entity.Property(nameof(ITenantOwned.TenantId)).IsConcurrencyToken();
            }
        }

        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            // ON DELETE RESTRICT unless a configuration asked for cascade explicitly (owned children on
            // the allow-list in Architecture.Tests). EF's own default for a required relationship is
            // cascade, which could delete business data with its parent.
            foreach (var foreignKey in entityType.GetForeignKeys()
                         .Where(fk => ((IConventionForeignKey)fk).GetDeleteBehaviorConfigurationSource() != ConfigurationSource.Explicit))
            {
                foreignKey.DeleteBehavior = DeleteBehavior.Restrict;
            }

            // The naming convention fixes a foreign key's name when the relationship is configured, from
            // the referenced table's name at that moment, so it depends on the order the configurations
            // run in (app_user's ran before tenant's table name was set, giving fk_app_user_tenants_...).
            // Named again here, once every table name is final.
            foreach (var foreignKey in entityType.GetForeignKeys())
            {
                foreignKey.SetConstraintName(ForeignKeyName(foreignKey));
            }

            // ix_ for indexes and ux_ for unique ones (docs/database.md); the snake_case naming
            // convention already names them ix_<table>_<columns>.
            foreach (var index in entityType.GetIndexes().Where(i => i.IsUnique))
            {
                var name = index.GetDatabaseName();
                if (name is not null && name.StartsWith("ix_", StringComparison.Ordinal))
                {
                    index.SetDatabaseName("ux_" + name[3..]);
                }
            }
        }
    }

    private void ApplyTenantFilter<T>(ModelBuilder modelBuilder) where T : class, ITenantOwned =>
        modelBuilder.Entity<T>().HasQueryFilter(TenantFilter, e => e.TenantId == CurrentTenantId);

    /// <summary><c>fk_&lt;table&gt;_&lt;referenced table&gt;_&lt;columns&gt;</c> (docs/database.md).</summary>
    public static string ForeignKeyName(IReadOnlyForeignKey foreignKey)
    {
        // GetTableName()!: every entity in this model is mapped to a table (no views, no owned-only types).
        var table = foreignKey.DeclaringEntityType.GetTableName()!;
        var store = StoreObjectIdentifier.Table(table, foreignKey.DeclaringEntityType.GetSchema());
        var columns = foreignKey.Properties.Select(p => p.GetColumnName(store));
        return $"fk_{table}_{foreignKey.PrincipalEntityType.GetTableName()}_{string.Join("_", columns)}";
    }
}
