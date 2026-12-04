using System.Data.Common;
using FleetCheck.Application.Auth;
using Microsoft.EntityFrameworkCore;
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
internal sealed partial class RefreshTokenCleanupJob(
    IServiceScopeFactory scopes,
    TimeProvider time,
    IOptions<JobOptions> options,
    ILogger<RefreshTokenCleanupJob> logger) : BackgroundService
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

    private async Task RunOnceAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IRefreshTokenCleanup>().RunAsync(stoppingToken);
        }
        catch (Exception exception) when (exception is DbException or DbUpdateException)
        {
            // The database is down or not migrated yet (the API can start before the migration bundle has
            // run in a new environment). Logged and tried again at the next run; letting it escape would stop
            // the whole API, which does not need this job to serve requests.
            LogRunFailed(logger, exception);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Refresh token cleanup failed; it runs again tomorrow")]
    private static partial void LogRunFailed(ILogger logger, Exception exception);
}
