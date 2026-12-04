namespace FleetCheck.Application.Demo;

/// <summary>Writes the demo organisations and accounts (<see cref="DemoAccounts"/>) if they are not there yet. Implemented in Infrastructure.</summary>
public interface IDemoSeeder
{
    Task SeedAsync(CancellationToken cancellationToken);
}
