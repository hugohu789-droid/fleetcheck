using FleetCheck.Application.Health;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FleetCheck.Infrastructure.Health;

internal sealed partial class DatabaseStatus(FleetCheckDbContext db, ILogger<DatabaseStatus> logger) : IDatabaseStatus
{
    public async Task<bool> IsUpAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await db.Database.CanConnectAsync(cancellationToken);
        }
        // CanConnectAsync returns false for most connection failures, but a missing or malformed
        // connection string throws. The health endpoint must still answer, reporting "down".
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogCheckFailed(logger, ex);
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Database health check failed")]
    private static partial void LogCheckFailed(ILogger logger, Exception exception);
}
