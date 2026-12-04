using FleetCheck.Application.Auth;
using FleetCheck.Application.Common;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Npgsql;

namespace FleetCheck.Integration.Tests.Auth;

/// <summary>
/// Refresh token cleanup (SPEC FR-A2): a daily job deletes refresh token rows 30 days after they expire or
/// are revoked. It runs for each organisation inside that organisation's tenant scope, then deletes the
/// Super Admin's rows (platform_refresh_token) with no scope. A run for one organisation leaves the others'
/// rows alone (SPEC 7.1 rule 4).
/// </summary>
public sealed class RefreshTokenCleanupTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
{
    private readonly FakeTimeProvider _clock = new(DateTimeOffset.FromUnixTimeSeconds(TimeProvider.System.GetUtcNow().ToUnixTimeSeconds()));
    private ApiFactory _factory = null!; // Set in InitializeAsync, which xUnit runs before each test.
    private AuthTestData _data = null!; // As above.

    public async Task InitializeAsync()
    {
        _factory = new ApiFactory(postgres.ConnectionString, services => services.AddSingleton<TimeProvider>(_clock));
        _data = await AuthTestData.CreateAsync(_factory, postgres.ConnectionString);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task ARunDeletesEveryOrganisationsAndThePlatformsTokensThirtyDaysAfterTheyExpireOrAreRevoked()
    {
        var a = await SeedAsync(_data.OrgAdminA);
        var b = await SeedAsync(_data.OrgAdminB);
        var platform = await SeedAsync(_data.SuperAdmin);

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<IRefreshTokenCleanup>().RunAsync(CancellationToken.None);
        }

        foreach (var seeded in new[] { a, b, platform })
        {
            Assert.Equal(seeded.Kept.Order(), (await TokenIdsAsync(seeded.Account)).Order());
        }
    }

    [Fact]
    public async Task ARunForOneOrganisationLeavesTheOtherOrganisationsAndThePlatformsRowsAlone()
    {
        var a = await SeedAsync(_data.OrgAdminA);
        var b = await SeedAsync(_data.OrgAdminB);
        var platform = await SeedAsync(_data.SuperAdmin);

        await using (var scope = _factory.Services.CreateAsyncScope())
        using (TenantScope.For(_data.TenantA))
        {
            await scope.ServiceProvider.GetRequiredService<IRefreshTokenCleanup>().DeleteOrganisationTokensAsync(CancellationToken.None);
        }

        Assert.Equal(a.Kept.Order(), (await TokenIdsAsync(_data.OrgAdminA)).Order());
        Assert.Equal(b.All.Order(), (await TokenIdsAsync(_data.OrgAdminB)).Order());
        Assert.Equal(platform.All.Order(), (await TokenIdsAsync(_data.SuperAdmin)).Order());
    }

    [Fact]
    public async Task TheOrganisationStepWithNoTenantScopeThrowsAndDeletesNothing()
    {
        // SPEC 7.1 rule 4: a job with no tenant context fails instead of reaching every organisation.
        var a = await SeedAsync(_data.OrgAdminA);
        var b = await SeedAsync(_data.OrgAdminB);

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var cleanup = scope.ServiceProvider.GetRequiredService<IRefreshTokenCleanup>();
            await Assert.ThrowsAsync<TenantContextMissingException>(() => cleanup.DeleteOrganisationTokensAsync(CancellationToken.None));
        }

        Assert.Equal(a.All.Order(), (await TokenIdsAsync(_data.OrgAdminA)).Order());
        Assert.Equal(b.All.Order(), (await TokenIdsAsync(_data.OrgAdminB)).Order());
    }

    [Fact]
    public async Task TheJobRunsOnceADayWhenJobsAreEnabled()
    {
        // The real hosted service, with jobs switched on (ApiFactory switches them off, so other tests are
        // not changed underneath). The run at start-up may come before or after the rows below are written,
        // so the rows are chosen to give the same result either way: the "due" rows are not yet due at
        // start-up and become due within a day, so only a daily run can delete them; the kept rows stay
        // short of 30 days for longer than the clock is advanced here. The exact 30-day line is tested above.
        var clock = new FakeTimeProvider(_clock.GetUtcNow());
        await using var factory = new ApiFactory(postgres.ConnectionString, services => services.AddSingleton<TimeProvider>(clock), jobsEnabled: true);
        _ = factory.Services;
        var now = clock.GetUtcNow();
        var orgDue = await InsertAsync(_data.OrgAdminA, expiresAt: now.AddDays(-29.5), revokedAt: null);
        var orgKept = new[]
        {
            await InsertAsync(_data.OrgAdminA, expiresAt: now.AddDays(-20), revokedAt: null),
            await InsertAsync(_data.OrgAdminA, expiresAt: now.AddDays(5), revokedAt: null),
        };
        var platformDue = await InsertAsync(_data.SuperAdmin, expiresAt: now.AddDays(3), revokedAt: now.AddDays(-29.5));
        var platformKept = await InsertAsync(_data.SuperAdmin, expiresAt: now.AddDays(3), revokedAt: now.AddDays(-20));

        // The clock moves a day at a time, at most 5 days, so the kept rows stay short of 30 days; the job
        // runs on its own thread, so the test polls for the result (bounded by wall time), not a fixed sleep.
        var deadline = TimeProvider.System.GetUtcNow().AddSeconds(30);
        var advancedDays = 0;
        while ((await TokenIdsAsync(_data.OrgAdminA)).Contains(orgDue) || (await TokenIdsAsync(_data.SuperAdmin)).Contains(platformDue))
        {
            Assert.True(TimeProvider.System.GetUtcNow() < deadline, "The job did not delete the due rows within 30 seconds.");
            if (advancedDays < 5)
            {
                clock.Advance(TimeSpan.FromDays(1));
                advancedDays++;
            }

            await Task.Delay(100);
        }

        Assert.Equal(orgKept.Order(), (await TokenIdsAsync(_data.OrgAdminA)).Order());
        Assert.Equal([platformKept], await TokenIdsAsync(_data.SuperAdmin));
    }

    // For one user: tokens on both sides of the 30-day line, by expiry and by revocation. The run happens at
    // "now"; a row is deleted from exactly 30 days after its expiry or revocation, whichever came first.
    private async Task<Seeded> SeedAsync(TestAccount account)
    {
        var now = _clock.GetUtcNow();
        var deleted = new List<Guid>
        {
            await InsertAsync(account, expiresAt: now.AddDays(-31), revokedAt: null),
            await InsertAsync(account, expiresAt: now.AddDays(-30), revokedAt: null),
            await InsertAsync(account, expiresAt: now.AddDays(3), revokedAt: now.AddDays(-30)),
            await InsertAsync(account, expiresAt: now.AddDays(-35), revokedAt: now.AddDays(-40)),
        };
        var kept = new List<Guid>
        {
            await InsertAsync(account, expiresAt: now.AddDays(-30).AddMicroseconds(1), revokedAt: null),
            await InsertAsync(account, expiresAt: now.AddDays(-29), revokedAt: null),
            await InsertAsync(account, expiresAt: now.AddDays(3), revokedAt: now.AddDays(-29)),
            await InsertAsync(account, expiresAt: now.AddDays(5), revokedAt: null),
        };
        return new Seeded(account, kept, [.. deleted, .. kept]);
    }

    private async Task<Guid> InsertAsync(TestAccount account, DateTimeOffset expiresAt, DateTimeOffset? revokedAt)
    {
        var id = Guid.CreateVersion7();
        var (table, columns, values) = account.TenantId is null
            ? ("platform_refresh_token", "platform_user_id", "@user")
            : ("refresh_token", "tenant_id, app_user_id", "@tenant, @user");
        await using var connection = new NpgsqlConnection(postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            $"""
            INSERT INTO {table} (id, {columns}, family_id, family_started_at, token_hash, expires_at, revoked_at, created_at, updated_at)
            VALUES (@id, {values}, @family, @started, @hash, @expires, @revoked, @started, @started)
            """,
            connection);
        command.Parameters.AddWithValue("id", id);
        command.Parameters.AddWithValue("tenant", (object?)account.TenantId ?? DBNull.Value);
        command.Parameters.AddWithValue("user", account.Id);
        command.Parameters.AddWithValue("family", Guid.CreateVersion7());
        command.Parameters.AddWithValue("started", expiresAt.AddDays(-7));
        command.Parameters.AddWithValue("hash", Guid.CreateVersion7().ToString("N"));
        command.Parameters.AddWithValue("expires", expiresAt);
        command.Parameters.AddWithValue("revoked", (object?)revokedAt ?? DBNull.Value);
        await command.ExecuteNonQueryAsync();
        return id;
    }

    private async Task<List<Guid>> TokenIdsAsync(TestAccount account)
    {
        var (table, column) = account.TenantId is null ? ("platform_refresh_token", "platform_user_id") : ("refresh_token", "app_user_id");
        await using var connection = new NpgsqlConnection(postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"SELECT id FROM {table} WHERE {column} = @user", connection);
        command.Parameters.AddWithValue("user", account.Id);
        await using var reader = await command.ExecuteReaderAsync();
        var ids = new List<Guid>();
        while (await reader.ReadAsync())
        {
            ids.Add(reader.GetGuid(0));
        }

        return ids;
    }

    private sealed record Seeded(TestAccount Account, List<Guid> Kept, List<Guid> All);
}
