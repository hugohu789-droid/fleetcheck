using FleetCheck.Domain.Common;
using FleetCheck.Domain.Tenants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FleetCheck.Infrastructure.Persistence;

/// <summary>EF Core context for the FleetCheck database.</summary>
/// <remarks>
/// Conventions (SPEC 8, CLAUDE.md): snake_case names (set where the context is registered), UUID keys,
/// the four audit columns and a row version on every entity.
/// </remarks>
public sealed class FleetCheckDbContext(DbContextOptions<FleetCheckDbContext> options) : DbContext(options)
{
    public DbSet<Tenant> Tenants => Set<Tenant>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(FleetCheckDbContext).Assembly);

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
}
