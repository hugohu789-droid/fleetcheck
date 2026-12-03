namespace FleetCheck.Application.Health;

/// <summary>Checks whether the database can be reached. Implemented in Infrastructure.</summary>
public interface IDatabaseStatus
{
    Task<bool> IsUpAsync(CancellationToken cancellationToken);
}
