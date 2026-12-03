namespace FleetCheck.Application.Common;

/// <summary>
/// The record does not exist, or belongs to another organisation; the two are not told apart, so IDs
/// cannot be probed (SPEC 7.1 rule 7). Returned as 404 problem details.
/// </summary>
public sealed class NotFoundException(string entity, Guid id) : Exception($"{entity} {id} was not found.")
{
    public string Entity { get; } = entity;

    public Guid Id { get; } = id;
}
