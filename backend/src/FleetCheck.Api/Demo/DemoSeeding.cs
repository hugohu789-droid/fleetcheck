using FleetCheck.Application.Demo;
using Microsoft.Extensions.Options;

namespace FleetCheck.Api.Demo;

/// <summary>
/// Writes the demo organisations and accounts, and reseeds their vehicles when due, at start-up when demo mode is on
/// (FR-A4, specs/demo-data.md). A hosted service's
/// StartAsync runs before the server takes requests, so the login page's accounts can sign in from the
/// first request. Database errors are handled in the seeder (it logs them and the API starts without the
/// demo data), so nothing is caught here.
/// </summary>
internal sealed class DemoSeeding(IServiceScopeFactory scopes, IOptions<DemoOptions> options) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (!options.Value.Enabled)
        {
            return;
        }

        await using var scope = scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IDemoSeeder>().SeedAsync(cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
