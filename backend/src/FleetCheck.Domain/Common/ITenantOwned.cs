namespace FleetCheck.Domain.Common;

/// <summary>
/// An entity that belongs to one organisation (SPEC 7.1). Its table has a NOT NULL <c>tenant_id</c>
/// with a foreign key to <c>tenant</c>, and every index on it starts with <c>tenant_id</c>
/// (docs/database.md; checked by Architecture.Tests).
/// </summary>
/// <remarks>The query filter and setting <see cref="TenantId"/> on save come with the tenant isolation task.</remarks>
public interface ITenantOwned
{
    Guid TenantId { get; }
}
