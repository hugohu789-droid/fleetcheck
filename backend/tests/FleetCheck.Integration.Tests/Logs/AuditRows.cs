using Npgsql;

namespace FleetCheck.Integration.Tests.Logs;

/// <summary>A row of <c>audit_log</c> or <c>platform_audit_log</c> with its field rows, read straight from the tables.</summary>
/// <param name="Table">Which table it is in.</param>
/// <param name="TenantId">Null in <c>platform_audit_log</c>.</param>
internal sealed record AuditRow(
    string Table,
    Guid Id,
    Guid? TenantId,
    string Action,
    string EntityType,
    Guid EntityId,
    Guid? ActedBy,
    string? ActedByKind,
    DateTimeOffset OccurredAt,
    IReadOnlyList<AuditFieldRow> Fields)
{
    /// <summary>The field row of that column; fails when there is not exactly one.</summary>
    public AuditFieldRow Field(string name) => Assert.Single(Fields, f => f.Field == name);
}

/// <param name="TenantId">Null in <c>platform_audit_log_field</c>.</param>
internal sealed record AuditFieldRow(Guid? TenantId, string Field, string? OldValue, string? NewValue, bool ValuesHidden);

internal static class AuditRows
{
    /// <summary>Every audit row, in both tables, about the entity, oldest first.</summary>
    public static Task<List<AuditRow>> OfEntityAsync(string connectionString, Guid entityId) =>
        ReadAsync(connectionString, "entity_id = @value", entityId);

    /// <summary>Every audit row in both tables.</summary>
    public static Task<List<AuditRow>> AllAsync(string connectionString) => ReadAsync(connectionString, "TRUE", null);

    /// <summary>Every old and new value in both field tables, for checking that a value never appears.</summary>
    public static async Task<List<string>> AllValuesAsync(string connectionString)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            SELECT v FROM (
                SELECT old_value AS v FROM audit_log_field UNION ALL SELECT new_value FROM audit_log_field
                UNION ALL SELECT old_value FROM platform_audit_log_field UNION ALL SELECT new_value FROM platform_audit_log_field
            ) AS values WHERE v IS NOT NULL
            """,
            connection);
        await using var reader = await command.ExecuteReaderAsync();
        var values = new List<string>();
        while (await reader.ReadAsync())
        {
            values.Add(reader.GetString(0));
        }

        return values;
    }

    private static async Task<List<AuditRow>> ReadAsync(string connectionString, string where, object? value)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            $"""
             SELECT * FROM (
                 SELECT 'audit_log' AS log_table, id, tenant_id, action, entity_type, entity_id, acted_by, acted_by_kind, occurred_at FROM audit_log
                 UNION ALL
                 SELECT 'platform_audit_log', id, NULL, action, entity_type, entity_id, acted_by, acted_by_kind, occurred_at FROM platform_audit_log
             ) AS log WHERE {where} ORDER BY occurred_at, id
             """,
            connection);
        if (value is not null)
        {
            command.Parameters.AddWithValue("value", value);
        }

        var rows = new List<(string Table, Guid Id, Guid? TenantId, string Action, string EntityType, Guid EntityId, Guid? ActedBy, string? Kind, DateTimeOffset At)>();
        await using (var reader = await command.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                rows.Add((
                    reader.GetString(0),
                    reader.GetGuid(1),
                    reader.IsDBNull(2) ? null : reader.GetGuid(2),
                    reader.GetString(3),
                    reader.GetString(4),
                    reader.GetGuid(5),
                    reader.IsDBNull(6) ? null : reader.GetGuid(6),
                    reader.IsDBNull(7) ? null : reader.GetString(7),
                    reader.GetFieldValue<DateTimeOffset>(8)));
            }
        }

        var result = new List<AuditRow>();
        foreach (var row in rows)
        {
            result.Add(new AuditRow(row.Table, row.Id, row.TenantId, row.Action, row.EntityType, row.EntityId, row.ActedBy, row.Kind, row.At,
                await FieldsAsync(connection, row.Table, row.Id)));
        }

        return result;
    }

    private static async Task<List<AuditFieldRow>> FieldsAsync(NpgsqlConnection connection, string table, Guid auditLogId)
    {
        var sql = table == "audit_log"
            ? "SELECT tenant_id, field, old_value, new_value, values_hidden FROM audit_log_field WHERE audit_log_id = @id ORDER BY field"
            : "SELECT NULL::uuid, field, old_value, new_value, values_hidden FROM platform_audit_log_field WHERE platform_audit_log_id = @id ORDER BY field";
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("id", auditLogId);
        await using var reader = await command.ExecuteReaderAsync();
        var fields = new List<AuditFieldRow>();
        while (await reader.ReadAsync())
        {
            fields.Add(new AuditFieldRow(
                reader.IsDBNull(0) ? null : reader.GetGuid(0),
                reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetString(3),
                reader.GetBoolean(4)));
        }

        return fields;
    }
}
