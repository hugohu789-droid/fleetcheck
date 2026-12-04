using FleetCheck.Application.Auth;
using Microsoft.Extensions.Options;

namespace FleetCheck.Api.Jobs;

/// <summary>
/// Runs <see cref="IRefreshTokenCleanup"/> when the API starts and then once a day (FR-A2). The cleanup
/// itself is in Infrastructure; this is only the schedule, here because the API is the process that runs,
/// and a hosted service needs the hosting libraries Infrastructure does not reference.
/// </summary>
/// <remarks>
/// Every replica runs it, and the API scales to zero, so a run at start-up keeps the tables clean even when
/// no replica lives a whole day. Two replicas running at once is safe: deleting is idempotent, and a batch
/// another replica deleted first is loaded again (RefreshTokenCleanup).
/// </remarks>
internal sealed class RefreshTokenCleanupJob(
    IServiceScopeFactory scopes,
    TimeProvider time,
    IOptions<JobOptions> options) : BackgroundService
{
    private static readonly TimeSpan _interval = TimeSpan.FromDays(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled)
        {
            return;
        }

        using var timer = new PeriodicTimer(_interval, time);
        do
        {
            await RunOnceAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    // Database errors are handled inside the cleanup, step by step (RefreshTokenCleanup.RunAsync), so the
    // API needs no persistence types here; anything else escaping is a defect and is not swallowed.
    private async Task RunOnceAsync(CancellationToken stoppingToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IRefreshTokenCleanup>().RunAsync(stoppingToken);
    }
}
