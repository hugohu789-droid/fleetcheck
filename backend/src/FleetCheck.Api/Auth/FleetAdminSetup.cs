using FleetCheck.Application.Auth;
using Microsoft.Extensions.Options;

namespace FleetCheck.Api.Auth;

/// <summary>
/// Creates FleetAdmin from its secrets at start-up (SPEC FR-A4), whether or not demo mode is on. A hosted
/// service's StartAsync runs before the server takes requests. Reading the options here runs their validator,
/// so a half-set or bad secret stops the API. Database errors are handled in the creator, which logs them, so
/// nothing is caught here.
/// </summary>
internal sealed partial class FleetAdminSetup(IServiceScopeFactory scopes, IOptions<FleetAdminOptions> options, ILogger<FleetAdminSetup> logger)
    : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value;
        if (!settings.IsConfigured)
        {
            LogNotConfigured(logger);
            return;
        }

        await using var scope = scopes.CreateAsyncScope();
        // IsConfigured has checked that both are set.
        await scope.ServiceProvider.GetRequiredService<IFleetAdminCreator>()
            .CreateAsync(settings.Email!, settings.InitialPassword!, cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    [LoggerMessage(Level = LogLevel.Information, Message = "FleetAdmin is not configured (FleetAdmin:Email and FleetAdmin:InitialPassword are not set); none is created")]
    private static partial void LogNotConfigured(ILogger logger);
}
