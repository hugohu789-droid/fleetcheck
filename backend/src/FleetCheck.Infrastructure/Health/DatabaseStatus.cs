using FleetCheck.Application.Health;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace FleetCheck.Infrastructure.Health;

// Takes the scope's service provider instead of the context: creating the context reads and converts
// the connection string, which throws when it is missing or malformed. Resolving it inside the try
// keeps that failure a "down" result instead of a 500 from the health endpoint.
internal sealed partial class DatabaseStatus(IServiceProvider services, ILogger<DatabaseStatus> logger) : IDatabaseStatus
{
    public async Task<bool> IsUpAsync(CancellationToken cancellationToken)
    {
        try
        {
            var db = services.GetRequiredService<FleetCheckDbContext>();
            return await db.Database.CanConnectAsync(cancellationToken);
        }
        // CanConnectAsync returns false for most connection failures, but a missing or malformed
        // connection string throws. The health endpoint must still answer, reporting only "down":
        // the exception is logged, never returned, because its text can name the host or user.
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogCheckFailed(logger, ex);
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Database health check failed")]
    private static partial void LogCheckFailed(ILogger logger, Exception exception);
}
