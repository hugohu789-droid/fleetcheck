using System.Net;
using FleetCheck.Integration.Tests.Auth;
using Npgsql;
using static FleetCheck.Integration.Tests.Auth.ChangePasswordCalls;

namespace FleetCheck.Integration.Tests.Logs;

/// <summary>
/// SPEC FR-L1 against the migrated database and the real API: a password change is recorded with the hash listed
/// as changed and never its value, the acting user comes from the access token, sign-in and refresh tokens are not
/// audited, and the tables refuse an UPDATE.
/// </summary>
public sealed class AuditLogAccountTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
{
    private ApiFactory _factory = null!; // Set in InitializeAsync, which xUnit runs before each test.
    private HttpClient _client = null!; // As above.
    private AuthTestData _data = null!; // As above.

    public async Task InitializeAsync()
    {
        _factory = new ApiFactory(postgres.ConnectionString);
        _client = _factory.CreateClient(RefreshCookie.NoCookieJar);
        _data = await AuthTestData.CreateAsync(_factory, postgres.ConnectionString);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task APasswordChangeIsRecordedWithTheHashListedAndNeverItsValue()
    {
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        var oldHash = await PasswordHashAsync("app_user", _data.OrgAdminA.Id);

        Assert.Equal(HttpStatusCode.NoContent, (await ChangeAsync(_client, token, Body())).Status);

        var newHash = await PasswordHashAsync("app_user", _data.OrgAdminA.Id);
        var row = Assert.Single(await AuditRows.OfEntityAsync(postgres.ConnectionString, _data.OrgAdminA.Id), r => r.Action == "Updated");
        Assert.Equal(("audit_log", _data.TenantA, "app_user"), (row.Table, row.TenantId, row.EntityType));
        Assert.Equal((_data.OrgAdminA.Id, "AppUser"), (row.ActedBy, row.ActedByKind));
        var hash = row.Field("password_hash");
        Assert.Equal(((string?)null, (string?)null, true), (hash.OldValue, hash.NewValue, hash.ValuesHidden));

        // Neither hash appears in any audit row, of any table.
        var values = await AuditRows.AllValuesAsync(postgres.ConnectionString);
        Assert.DoesNotContain(values, v => v.Contains(oldHash, StringComparison.Ordinal) || v.Contains(newHash, StringComparison.Ordinal));
    }

    [Fact]
    public async Task TheSuperAdminsPasswordChangeIsRecordedInThePlatformLogAsAPlatformUser()
    {
        var token = await AuthTestData.SignInAsync(_client, _data.SuperAdmin);

        Assert.Equal(HttpStatusCode.NoContent, (await ChangeAsync(_client, token, Body())).Status);

        var row = Assert.Single(await AuditRows.OfEntityAsync(postgres.ConnectionString, _data.SuperAdmin.Id), r => r.Action == "Updated");
        Assert.Equal(("platform_audit_log", "platform_user", _data.SuperAdmin.Id, "PlatformUser"), (row.Table, row.EntityType, row.ActedBy, row.ActedByKind));
        Assert.True(row.Field("password_hash").ValuesHidden);
    }

    [Fact]
    public async Task ASignInWritesNoAuditRow()
    {
        // A sign-in saves a refresh token and a security log row, neither of them audited (SPEC FR-L1).
        var before = (await AuditRows.AllAsync(postgres.ConnectionString)).Count;

        var session = await RefreshCookie.SignInAsync(_client, _data.OrgUserA);
        Assert.Equal(HttpStatusCode.OK, await RefreshStatusAsync(_client, session.RefreshToken));

        Assert.Equal(before, (await AuditRows.AllAsync(postgres.ConnectionString)).Count);
    }

    [Theory]
    [InlineData("audit_log")]
    [InlineData("audit_log_field")]
    [InlineData("platform_audit_log")]
    [InlineData("platform_audit_log_field")]
    public async Task TheDatabaseRefusesAnUpdateOfAnAuditRow(string table)
    {
        // A password change writes a row and field rows in both organisation and platform logs between them.
        await ChangeAsync(_client, await AuthTestData.SignInAsync(_client, _data.OrgAdminA), Body());
        await ChangeAsync(_client, await AuthTestData.SignInAsync(_client, _data.SuperAdmin), Body());
        await using var connection = new NpgsqlConnection(postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"UPDATE {table} SET created_at = created_at", connection);

        var refused = await Assert.ThrowsAsync<PostgresException>(() => command.ExecuteNonQueryAsync());

        Assert.Contains("never changed", refused.MessageText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheDatabaseAllowsADeleteForTheRetentionJob()
    {
        // No DELETE trigger: the retention job (FR-L6) will delete old rows, field rows first.
        await ChangeAsync(_client, await AuthTestData.SignInAsync(_client, _data.OrgAdminA), Body());
        await using var connection = new NpgsqlConnection(postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "DELETE FROM audit_log_field WHERE audit_log_id IN (SELECT id FROM audit_log WHERE entity_id = @id); DELETE FROM audit_log WHERE entity_id = @id",
            connection);
        command.Parameters.AddWithValue("id", _data.OrgAdminA.Id);

        Assert.True(await command.ExecuteNonQueryAsync() > 0);
        Assert.Empty(await AuditRows.OfEntityAsync(postgres.ConnectionString, _data.OrgAdminA.Id));
    }

    private async Task<string> PasswordHashAsync(string table, Guid id)
    {
        await using var connection = new NpgsqlConnection(postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"SELECT password_hash FROM {table} WHERE id = @id", connection);
        command.Parameters.AddWithValue("id", id);
        return (string)(await command.ExecuteScalarAsync())!; // The account exists: the test created it.
    }
}
