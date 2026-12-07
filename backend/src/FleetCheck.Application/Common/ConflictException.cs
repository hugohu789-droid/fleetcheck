namespace FleetCheck.Application.Common;

/// <summary>
/// The record changed since the caller read it: the row version sent is not the stored one, or another write
/// committed before this one's save (docs/backend.md). Returned as 409 problem details.
/// </summary>
public sealed class ConflictException(string entity, Guid id) : Exception($"{entity} {id} was changed by someone else; read it again.")
{
    public string Entity { get; } = entity;

    public Guid Id { get; } = id;
}
