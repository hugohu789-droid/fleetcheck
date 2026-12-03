namespace FleetCheck.Application.Health;

/// <summary>Use case for GET /api/health: the API version and whether the database is reachable.</summary>
public sealed class GetHealth(IDatabaseStatus databaseStatus, IAppVersion appVersion)
{
    public async Task<HealthDto> ExecuteAsync(CancellationToken cancellationToken)
    {
        var databaseUp = await databaseStatus.IsUpAsync(cancellationToken);
        return new HealthDto(
            Status: databaseUp ? "ok" : "degraded",
            Version: appVersion.Value,
            Database: databaseUp ? "up" : "down");
    }
}
