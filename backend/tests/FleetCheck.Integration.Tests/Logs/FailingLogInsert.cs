using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace FleetCheck.Integration.Tests.Logs;

/// <summary>Fails, while armed, any command that inserts a row in a security log, as a database error at that INSERT would.</summary>
internal sealed class FailingLogInsert : DbCommandInterceptor
{
    private volatile bool _armed;

    public bool Armed
    {
        get => _armed;
        set => _armed = value;
    }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default) =>
        _armed && (command.CommandText.Contains("INSERT INTO security_log", StringComparison.Ordinal) || command.CommandText.Contains("INSERT INTO platform_security_log", StringComparison.Ordinal))
            ? throw new InvalidOperationException("The test failed the security log insert.")
            : ValueTask.FromResult(result);
}
