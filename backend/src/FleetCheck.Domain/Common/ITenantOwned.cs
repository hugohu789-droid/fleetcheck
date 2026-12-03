namespace FleetCheck.Domain.Common;

/// <summary>
/// An entity that belongs to one organisation (SPEC 7.1). Its table has a NOT NULL <c>tenant_id</c>
/// with a foreign key to <c>tenant</c>, and every index on it starts with <c>tenant_id</c>
/// (docs/database.md; checked by Architecture.Tests).
/// </summary>
/// <remarks>
/// Infrastructure adds the tenant query filter to every such entity and sets <see cref="TenantId"/> on
/// save from the current tenant, so an entity never takes it from its constructor or from input
/// (SPEC 7.1 rules 1 to 3).
/// </remarks>
public interface ITenantOwned
{
    Guid TenantId { get; }
}
