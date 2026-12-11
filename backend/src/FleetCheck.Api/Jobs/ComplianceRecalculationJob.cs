using FleetCheck.Application.Compliance;
using Microsoft.Extensions.Options;

namespace FleetCheck.Api.Jobs;

/// <summary>
/// Runs <see cref="IComplianceRecalculation"/> when the API starts and then once a day (FR-C5), so due items move to
/// due soon and overdue as days pass. The recalculation is in Infrastructure; this is only the schedule, as
/// <see cref="RefreshTokenCleanupJob"/>.
/// </summary>
/// <remarks>
/// The API scales to zero, so the run at start-up keeps statuses current even when no replica lives a whole day.
/// Two replicas running at once, or a run and a write, are safe: each vehicle is recalculated with its row locked and
/// its facts read from the locked row (ComplianceRecalculation), so the last to run works from what the other committed.
/// </remarks>
internal sealed class ComplianceRecalculationJob(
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

    // Database errors are handled inside, organisation by organisation (ComplianceRecalculation.RunDailyAsync).
    private async Task RunOnceAsync(CancellationToken stoppingToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IComplianceRecalculation>().RunDailyAsync(stoppingToken);
    }
}
