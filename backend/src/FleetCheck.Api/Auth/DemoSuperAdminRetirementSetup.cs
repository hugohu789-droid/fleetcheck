using FleetCheck.Application.Auth;

namespace FleetCheck.Api.Auth;

/// <summary>
/// Retires the old public Super Admin at start-up (SPEC FR-A4), whether or not demo mode is on: the row exists
/// whatever the setting is now. Registered after <see cref="FleetAdminSetup"/>, and hosted services start in order,
/// so FleetAdmin is created first in the same start. Database errors are handled in the retirement, which logs
/// them, so nothing is caught here.
/// </summary>
internal sealed class DemoSuperAdminRetirementSetup(IServiceScopeFactory scopes) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IDemoSuperAdminRetirement>().RetireAsync(cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
