namespace FleetCheck.Domain.Common;

/// <summary>Base class of every stored entity: a UUID key.</summary>
/// <remarks>
/// The key is a UUID v7, assigned in Infrastructure when the entity is added (docs/database.md), not
/// here: generating it reads the system clock, which Domain must not do.
/// Audit columns and the row version are mapped in Infrastructure, so Domain stays free of storage
/// concerns.
/// </remarks>
public abstract class Entity
{
    public Guid Id { get; private set; }
}
