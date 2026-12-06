using FleetCheck.Application.Common;
using FleetCheck.Application.Logs;
using FleetCheck.Domain.Logs;
using FleetCheck.Domain.Tenants;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace FleetCheck.Integration.Tests.Logs;

/// <summary>
/// The security log tables (SPEC FR-L2, FR-L6, docs/database.md): rows are only added, each reason belongs to its
/// event, and a row is always stored as its own event's organisation's.
/// </summary>
public sealed class SecurityLogStorageTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
{
    private ApiFactory _factory = null!; // Set in InitializeAsync, which xUnit runs before each test.
    private Guid _tenantA;
    private Guid _tenantB;

    public async Task InitializeAsync()
    {
        _factory = new ApiFactory(postgres.ConnectionString);
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
        await db.Database.MigrateAsync();
        var (a, b) = (new Tenant($"Log A {Guid.CreateVersion7():N}"), new Tenant($"Log B {Guid.CreateVersion7():N}"));
        db.Tenants.AddRange(a, b);
        await db.SaveChangesAsync();
        (_tenantA, _tenantB) = (a.Id, b.Id);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public void Dispose() => _factory.Dispose();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ASaveThatChangesALogRowFails(bool platform)
    {
        var userId = Guid.CreateVersion7();
        await RecordAsync(SignedOut(userId, platform ? null : _tenantA));

        using var _ = platform ? null : TenantScope.For(_tenantA);
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
        SecurityLogEntryBase row = platform
            ? await db.Set<PlatformSecurityLogEntry>().SingleAsync(e => e.PlatformUserId == userId)
            : await db.Set<SecurityLogEntry>().SingleAsync(e => e.AppUserId == userId);
        db.Entry(row).Property(e => e.UserAgent).CurrentValue = "changed";

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        Assert.Contains("never changed or deleted", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ASaveThatDeletesALogRowFails(bool platform)
    {
        var userId = Guid.CreateVersion7();
        await RecordAsync(SignedOut(userId, platform ? null : _tenantA));

        using var _ = platform ? null : TenantScope.For(_tenantA);
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
        SecurityLogEntryBase row = platform
            ? await db.Set<PlatformSecurityLogEntry>().SingleAsync(e => e.PlatformUserId == userId)
            : await db.Set<SecurityLogEntry>().SingleAsync(e => e.AppUserId == userId);
        db.Remove(row);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        Assert.Contains("never changed or deleted", error.Message, StringComparison.Ordinal);
        Assert.Single(await SecurityLogRows.OfUserAsync(postgres.ConnectionString, userId));
    }

    [Theory]
    [InlineData("security_log")]
    [InlineData("platform_security_log")]
    public async Task TheDatabaseRefusesAnUpdateOfALogRow(string table)
    {
        // The path the interceptor cannot see: SQL that does not go through a save.
        var userId = Guid.CreateVersion7();
        await RecordAsync(SignedOut(userId, table == "security_log" ? _tenantA : null));
        var column = table == "security_log" ? "app_user_id" : "platform_user_id";

        var error = await Assert.ThrowsAsync<PostgresException>(() =>
            ExecuteAsync($"UPDATE {table} SET user_agent = 'changed' WHERE {column} = @user", userId));

        Assert.Contains("never changed", error.MessageText, StringComparison.Ordinal);
        Assert.Null(Assert.Single(await SecurityLogRows.OfUserAsync(postgres.ConnectionString, userId)).UserAgent);
    }

    [Theory]
    [InlineData("SignedOut", "'WrongPassword'")] // Not a refusal: no reason.
    [InlineData("SignInRefused", "NULL")] // A refusal needs one.
    [InlineData("SignInRefused", "'DemoAccount'")] // A password-change reason on a sign-in.
    [InlineData("PasswordChangeRefused", "'NoAccount'")] // A sign-in reason on a password change.
    [InlineData("SignInRefused", "'Anything'")]
    [InlineData("Anything", "NULL")]
    public async Task TheDatabaseRefusesAReasonThatDoesNotBelongToItsEvent(string type, string reason)
    {
        foreach (var table in new[] { "security_log", "platform_security_log" })
        {
            var tenantColumn = table == "security_log" ? "tenant_id, " : "";
            var tenantValue = table == "security_log" ? "@tenant, " : "";
            var error = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(
                $"""
                 INSERT INTO {table} (id, {tenantColumn}occurred_at, event, reason, created_at, updated_at)
                 VALUES (gen_random_uuid(), {tenantValue}now(), '{type}', {reason}, now(), now())
                 """,
                _tenantA));

            Assert.Equal(PostgresErrorCodes.CheckViolation, error.SqlState);
        }
    }

    [Fact]
    public async Task EveryAllowedPairIsAcceptedByTheDatabase()
    {
        // The domain's list (SecurityEventReasons) and the check constraint must agree: a pair the domain allows but
        // the table refuses would fail that event's insert.
        foreach (var type in Enum.GetValues<SecurityEventType>())
        {
            var reasons = SecurityEventReasons.For(type).Count == 0 ? [null] : SecurityEventReasons.For(type).Cast<SecurityEventReason?>();
            foreach (var reason in reasons)
            {
                await RecordAsync(new SecurityEvent(type, reason, Guid.CreateVersion7(), _tenantA));
                await RecordAsync(new SecurityEvent(type, reason, Guid.CreateVersion7(), TenantId: null));
            }
        }
    }

    [Fact]
    public async Task AddRefusesAnEventOfAnotherOrganisationThanTheCurrentOne()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var log = scope.ServiceProvider.GetRequiredService<ISecurityLog>();

        using (TenantScope.For(_tenantA))
        {
            Assert.Throws<InvalidOperationException>(() => log.Add(SignedOut(Guid.CreateVersion7(), _tenantB)));
            Assert.Throws<InvalidOperationException>(() => log.Add(SignedOut(Guid.CreateVersion7(), tenantId: null)));
        }

        // With no current tenant, an organisation's event cannot be added either: its row would get no tenant.
        Assert.Throws<InvalidOperationException>(() => log.Add(SignedOut(Guid.CreateVersion7(), _tenantA)));
        Assert.False(scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>().ChangeTracker.HasChanges());
    }

    [Fact]
    public async Task AddedInsideItsOrganisationsScopeTheRowIsStoredAsThatOrganisations()
    {
        var userId = Guid.CreateVersion7();
        using (TenantScope.For(_tenantB))
        {
            await using var scope = _factory.Services.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<ISecurityLog>().Add(SignedOut(userId, _tenantB));
            await scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>().SaveChangesAsync();
        }

        var row = Assert.Single(await SecurityLogRows.OfUserAsync(postgres.ConnectionString, userId));
        Assert.Equal(("security_log", _tenantB), (row.Table, row.TenantId));
    }

    [Fact]
    public async Task RecordOpensTheEventsOwnOrganisationsScope()
    {
        var userId = Guid.CreateVersion7();

        await RecordAsync(SignedOut(userId, _tenantB));

        var row = Assert.Single(await SecurityLogRows.OfUserAsync(postgres.ConnectionString, userId));
        Assert.Equal(("security_log", _tenantB), (row.Table, row.TenantId));
        Assert.Null(TenantScope.Current);
    }

    [Fact]
    public async Task RecordRefusesToSaveAnythingElseWaitingInTheContext()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
        var name = $"Half-done {Guid.CreateVersion7():N}";
        db.Tenants.Add(new Tenant(name));
        var userId = Guid.CreateVersion7();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            scope.ServiceProvider.GetRequiredService<ISecurityLog>().RecordAsync(SignedOut(userId, tenantId: null)));

        Assert.Empty(await SecurityLogRows.OfUserAsync(postgres.ConnectionString, userId));
        await using var check = _factory.Services.CreateAsyncScope();
        Assert.False(await check.ServiceProvider.GetRequiredService<FleetCheckDbContext>().Tenants.AnyAsync(t => t.Name == name));
    }

    private static SecurityEvent SignedOut(Guid userId, Guid? tenantId) => new(SecurityEventType.SignedOut, Reason: null, userId, tenantId);

    private async Task RecordAsync(SecurityEvent securityEvent)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ISecurityLog>().RecordAsync(securityEvent);
    }

    private async Task ExecuteAsync(string sql, Guid value)
    {
        await using var connection = new NpgsqlConnection(postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("user", value);
        command.Parameters.AddWithValue("tenant", value);
        await command.ExecuteNonQueryAsync();
    }
}
