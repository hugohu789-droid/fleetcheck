using System.Diagnostics;
using System.Globalization;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace FleetCheck.Integration.Tests;

/// <summary>Plain SQL helpers for tests that need a database of their own or a row lock held from outside the API.</summary>
internal static class TestDatabases
{
    /// <summary>A new, migrated database in the fixture's container.</summary>
    public static async Task<string> NewAsync(PostgresFixture postgres, string prefix)
    {
        var builder = new NpgsqlConnectionStringBuilder(postgres.ConnectionString) { Database = $"{prefix}_{Guid.NewGuid():N}" };
        await using (var connection = new NpgsqlConnection(postgres.ConnectionString))
        {
            await connection.OpenAsync();
            await using var create = new NpgsqlCommand($"CREATE DATABASE {builder.Database}", connection);
            await create.ExecuteNonQueryAsync();
        }

        await using var factory = new ApiFactory(builder.ConnectionString);
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>().Database.MigrateAsync();
        return builder.ConnectionString;
    }

    public static async Task<List<object[]>> QueryAsync(string database, string sql, params NpgsqlParameter[] parameters)
    {
        await using var connection = new NpgsqlConnection(database);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddRange(parameters);
        await using var reader = await command.ExecuteReaderAsync();
        var rows = new List<object[]>();
        while (await reader.ReadAsync())
        {
            var row = new object[reader.FieldCount];
            reader.GetValues(row);
            rows.Add(row);
        }

        return rows;
    }

    public static async Task<long> CountAsync(string database, string sql, params NpgsqlParameter[] parameters) =>
        (long)(await QueryAsync(database, sql, parameters))[0][0];

    public static async Task ExecuteAsync(string database, string sql, params NpgsqlParameter[] parameters)
    {
        await using var connection = new NpgsqlConnection(database);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddRange(parameters);
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>
    /// Readiness check, not a sleep: polls until at least <paramref name="count"/> other connections wait on a lock in
    /// a query containing <paramref name="queryText"/>. Each test class has its own database server, so no other
    /// class's wait is seen.
    /// </summary>
    public static async Task WaitForLockWaitsAsync(string database, string queryText, int count = 1)
    {
        await using var connection = new NpgsqlConnection(database);
        await connection.OpenAsync();
        var waited = Stopwatch.StartNew();
        while (true)
        {
            await using var command = new NpgsqlCommand(
                "SELECT count(*) FROM pg_stat_activity WHERE wait_event_type = 'Lock' AND position(@text in query) > 0", connection);
            command.Parameters.AddWithValue("text", queryText);
            if (Convert.ToInt64(await command.ExecuteScalarAsync(), CultureInfo.InvariantCulture) >= count)
            {
                return;
            }

            if (waited.Elapsed > TimeSpan.FromSeconds(30))
            {
                throw new TimeoutException($"Fewer than {count} queries containing '{queryText}' waited on a lock.");
            }

            await Task.Delay(TimeSpan.FromMilliseconds(20));
        }
    }
}
