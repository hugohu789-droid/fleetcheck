using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.ValueGeneration;

namespace FleetCheck.Infrastructure.Persistence;

/// <summary>
/// Generates primary keys as UUID v7 (docs/database.md). Time-ordered keys keep new rows together in
/// the primary key index instead of spreading them like random UUIDs. Generated in the application,
/// so an entity has its key as soon as it is added, before the row is written.
/// </summary>
internal sealed class UuidV7ValueGenerator : ValueGenerator<Guid>
{
    public override bool GeneratesTemporaryValues => false;

    public override Guid Next(EntityEntry entry) => Guid.CreateVersion7();
}
