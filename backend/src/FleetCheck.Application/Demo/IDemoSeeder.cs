namespace FleetCheck.Application.Demo;

/// <summary>
/// Writes the demo organisations and accounts (<see cref="DemoAccounts"/>) if they are not there yet, and each demo
/// organisation's vehicles when they are missing, an older version or more than 7 days old (specs/demo-data.md).
/// Implemented in Infrastructure.
/// </summary>
public interface IDemoSeeder
{
    Task SeedAsync(CancellationToken cancellationToken);
}
