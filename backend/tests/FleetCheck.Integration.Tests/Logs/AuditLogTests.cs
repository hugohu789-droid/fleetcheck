using System.Data.Common;
using System.Security.Claims;
using FleetCheck.Application.Common;
using FleetCheck.Domain.Logs;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace FleetCheck.Integration.Tests.Logs;

/// <summary>
/// SPEC FR-L1, the audit interceptor: every create, update and delete of an audited entity writes one row with
/// when, the action, the entity and the acting user, and a row per changed field with its old and new values as
/// text, in the same save as the change. An organisation's entity goes to <c>audit_log</c>, any other to
/// <c>platform_audit_log</c>. A save that does not complete leaves no row behind for a later save.
/// </summary>
public sealed class AuditLogTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private readonly FailingCommands _failing = new();
    private AuditProbeDatabase _db = null!; // Set in InitializeAsync, which xUnit runs before each test.

    public async Task InitializeAsync() =>
        _db = await AuditProbeDatabase.CreateAsync(postgres, "audit_log_tests", options => options.AddInterceptors(_failing));

    public async Task DisposeAsync() => await _db.DisposeAsync();

    [Fact]
    public async Task ACreateRecordsEveryFieldsNewValueInTheOrganisationsLog()
    {
        using var _ = TenantScope.For(_db.TenantA);
        await using var scope = _db.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
        var probe = new AuditProbe("First");
        probe.Set("First", ProbeColour.Blue, new DateOnly(2026, 12, 31), new DateTimeOffset(2026, 12, 7, 0, 4, 5, TimeSpan.Zero), 42, true);
        db.Add(probe);

        await db.SaveChangesAsync();

        var row = Assert.Single(await AuditRows.OfEntityAsync(_db.ConnectionString, probe.Id));
        Assert.Equal(("audit_log", _db.TenantA, "Created", "test_audit_probe"), (row.Table, row.TenantId, row.Action, row.EntityType));
        Assert.Equal(((Guid?)null, (string?)null), (row.ActedBy, row.ActedByKind));

        // Every recorded column, as text in the invariant culture: the enum by name, the date as ISO, the instant
        // in UTC. Not id, tenant_id, the audit columns or the row version: the audit row stands for those.
        Assert.Equal(["active", "colour", "count", "due_on", "name", "seen_at"], row.Fields.Select(f => f.Field));
        Assert.All(row.Fields, f => Assert.Equal((_db.TenantA, (string?)null, false), (f.TenantId, f.OldValue, f.ValuesHidden)));
        Assert.Equal("true", row.Field("active").NewValue);
        Assert.Equal("Blue", row.Field("colour").NewValue);
        Assert.Equal("42", row.Field("count").NewValue);
        Assert.Equal("2026-12-31", row.Field("due_on").NewValue);
        Assert.Equal("First", row.Field("name").NewValue);
        Assert.Equal("2026-12-07T00:04:05.0000000+00:00", row.Field("seen_at").NewValue);
    }

    [Fact]
    public async Task AnUpdateRecordsOnlyTheChangedFieldsWithOldAndNewValues()
    {
        var id = await _db.AddProbeAsync(_db.TenantA, "Before");
        using var _ = TenantScope.For(_db.TenantA);
        await using var scope = _db.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
        var probe = await db.Set<AuditProbe>().SingleAsync(p => p.Id == id);
        probe.Set("After", ProbeColour.Red, new DateOnly(2027, 1, 2), null, 0, false);

        await db.SaveChangesAsync();

        var row = Assert.Single(await AuditRows.OfEntityAsync(_db.ConnectionString, id), r => r.Action == "Updated");
        Assert.Equal(("audit_log", _db.TenantA), (row.Table, row.TenantId));

        // Colour, seen_at, count and active kept their values, so only name and due_on are listed; a value that
        // was NULL is NULL.
        Assert.Equal(["due_on", "name"], row.Fields.Select(f => f.Field));
        Assert.Equal(((string?)null, "2027-01-02"), (row.Field("due_on").OldValue, row.Field("due_on").NewValue));
        Assert.Equal(("Before", "After"), (row.Field("name").OldValue, row.Field("name").NewValue));
    }

    [Fact]
    public async Task ASaveThatChangesNoRecordedFieldWritesNoRow()
    {
        var id = await _db.AddProbeAsync(_db.TenantA, "Same");
        using var _ = TenantScope.For(_db.TenantA);
        await using var scope = _db.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
        var probe = await db.Set<AuditProbe>().SingleAsync(p => p.Id == id);

        // Marked modified with the same values: the UPDATE runs and the audit columns change, nothing recorded does.
        probe.Rename("Same");
        db.Entry(probe).State = EntityState.Modified;
        await db.SaveChangesAsync();

        Assert.DoesNotContain(await AuditRows.OfEntityAsync(_db.ConnectionString, id), r => r.Action == "Updated");
    }

    [Fact]
    public async Task ADeleteRecordsTheOldValues()
    {
        var id = await _db.AddProbeAsync(_db.TenantA, "Gone");
        using var _ = TenantScope.For(_db.TenantA);
        await using var scope = _db.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
        db.Remove(await db.Set<AuditProbe>().SingleAsync(p => p.Id == id));

        await db.SaveChangesAsync();

        var row = Assert.Single(await AuditRows.OfEntityAsync(_db.ConnectionString, id), r => r.Action == "Deleted");
        Assert.All(row.Fields, f => Assert.Null(f.NewValue));
        Assert.Equal("Gone", row.Field("name").OldValue);
        Assert.Equal("Red", row.Field("colour").OldValue);
    }

    [Fact]
    public async Task AnEntityOfNoOrganisationIsRecordedInThePlatformLog()
    {
        // The two organisations were created with no tenant scope and nobody signed in.
        var row = Assert.Single(await AuditRows.OfEntityAsync(_db.ConnectionString, _db.TenantA));

        Assert.Equal(("platform_audit_log", (Guid?)null, "Created", "tenant"), (row.Table, row.TenantId, row.Action, row.EntityType));
        Assert.Equal("Organisation A", row.Field("name").NewValue);
        Assert.All(row.Fields, f => Assert.Null(f.TenantId));
    }

    [Fact]
    public async Task AnOrganisationUsersChangeRecordsTheUserAndItsKind()
    {
        var user = Guid.CreateVersion7();
        await using var scope = _db.Factory.Services.CreateAsyncScope();
        SignIn(scope, user, _db.TenantA);
        var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
        var probe = new AuditProbe("By a user");
        db.Add(probe);

        await db.SaveChangesAsync();

        var row = Assert.Single(await AuditRows.OfEntityAsync(_db.ConnectionString, probe.Id));
        Assert.Equal(("audit_log", _db.TenantA, user, "AppUser"), (row.Table, row.TenantId, row.ActedBy, row.ActedByKind));
    }

    [Fact]
    public async Task ASuperAdminInsideAnOrganisationsScopeIsRecordedAsAPlatformUserInThatOrganisationsLog()
    {
        var superAdmin = Guid.CreateVersion7();
        using var _ = TenantScope.For(_db.TenantB);
        await using var scope = _db.Factory.Services.CreateAsyncScope();
        SignIn(scope, superAdmin, tenantId: null);
        var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
        var probe = new AuditProbe("By the Super Admin");
        db.Add(probe);

        await db.SaveChangesAsync();

        var row = Assert.Single(await AuditRows.OfEntityAsync(_db.ConnectionString, probe.Id));
        Assert.Equal(("audit_log", _db.TenantB, superAdmin, "PlatformUser"), (row.Table, row.TenantId, row.ActedBy, row.ActedByKind));
    }

    [Fact]
    public async Task WhenTheAuditRowCannotBeSavedTheChangeIsNotSavedEither()
    {
        using var _ = TenantScope.For(_db.TenantA);
        await using var scope = _db.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
        var probe = new AuditProbe("Never saved");
        db.Add(probe);
        _failing.FailWhen = c => c.CommandText.Contains("INSERT INTO audit_log", StringComparison.Ordinal);

        await Assert.ThrowsAnyAsync<Exception>(() => db.SaveChangesAsync());

        _failing.FailWhen = null;
        Assert.Empty(await AuditRows.OfEntityAsync(_db.ConnectionString, probe.Id));
        Assert.Null(await ProbeOrNullAsync(probe.Id));
    }

    [Fact]
    public async Task AfterALaterInterceptorRefusesASaveTheNextSaveWritesOnlyItsOwnRows()
    {
        // LogAppendOnlyInterceptor runs after the audit interceptor and refuses a changed log row; EF Core does not
        // report that to SaveChangesFailed, so only the check at the start of the next save removes A's rows.
        await using var scope = _db.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
        var refused = new AuditProbe("Refused in A");
        var logRow = new PlatformSecurityLogEntry(null, DateTimeOffset.UnixEpoch, SecurityEventType.SignedOut, null, null, null);
        using (TenantScope.For(_db.TenantA))
        {
            db.Add(refused);
            db.Attach(logRow).State = EntityState.Modified;
            await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        }

        await AssertTheNextSaveInBWritesOnlyItsOwnRowsAsync(db, refused, logRow);
    }

    [Fact]
    public async Task AfterAConcurrencyConflictTheNextSaveWritesOnlyItsOwnRowsAndARetryOneRow()
    {
        var id = await _db.AddProbeAsync(_db.TenantA, "Original");
        await using var scope = _db.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
        AuditProbe stale;
        using (TenantScope.For(_db.TenantA))
        {
            stale = await db.Set<AuditProbe>().SingleAsync(p => p.Id == id);
            await RenameElsewhereAsync(id, "Changed by someone else");
            stale.Rename("Stale change");
            var conflict = await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => db.SaveChangesAsync());

            // The caller can still do what a 409 handler would: reload and try again.
            await conflict.Entries.Single().ReloadAsync();
            stale.Rename("Retried change");
            await db.SaveChangesAsync();
        }

        var updates = (await AuditRows.OfEntityAsync(_db.ConnectionString, id)).Where(r => r.Action == "Updated").ToList();
        Assert.Equal(["Changed by someone else", "Retried change"], updates.Select(r => r.Field("name").NewValue));
        Assert.DoesNotContain(await AuditRows.AllValuesAsync(_db.ConnectionString), v => v == "Stale change");

        // And a conflict that is not retried leaves nothing for the next save either.
        using (TenantScope.For(_db.TenantA))
        {
            await RenameElsewhereAsync(id, "Changed again elsewhere");
            stale.Rename("Never written");
            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => db.SaveChangesAsync());
        }

        await AssertTheNextSaveInBWritesOnlyItsOwnRowsAsync(db, stale);
        Assert.DoesNotContain(await AuditRows.AllValuesAsync(_db.ConnectionString), v => v == "Never written");
    }

    [Fact]
    public async Task AfterAConstraintViolationTheNextSaveWritesOnlyItsOwnRows()
    {
        await using var scope = _db.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
        var invalid = new AuditProbe("Refused by the database");
        using (TenantScope.For(_db.TenantA))
        {
            db.Add(invalid);
            db.Entry(invalid).Property(p => p.Name).CurrentValue = null!; // name is NOT NULL: the INSERT fails.
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }

        await AssertTheNextSaveInBWritesOnlyItsOwnRowsAsync(db, invalid);
    }

    [Fact]
    public async Task AfterACanceledSaveTheNextSaveWritesOnlyItsOwnRows()
    {
        await using var scope = _db.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
        var canceled = new AuditProbe("Canceled in A");
        using (TenantScope.For(_db.TenantA))
        {
            db.Add(canceled);
            _failing.FailWhen = c => c.CommandText.Contains("INSERT INTO", StringComparison.Ordinal);
            _failing.Throw = () => new OperationCanceledException();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => db.SaveChangesAsync());
            _failing.FailWhen = null;
        }

        await AssertTheNextSaveInBWritesOnlyItsOwnRowsAsync(db, canceled);
    }

    [Fact]
    public async Task TheAuditInterceptorRunsBeforeEveryOtherSaveChangesInterceptor()
    {
        // It reads the values to record before the others run, and its rows go through them (AuditLogInterceptor).
        await using var scope = _db.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
        var interceptors = db.GetService<IDbContextOptions>().FindExtension<CoreOptionsExtension>()!.Interceptors!; // The app adds its interceptors, so both are set.

        Assert.Equal("AuditLogInterceptor", interceptors.OfType<ISaveChangesInterceptor>().First().GetType().Name);
    }

    [Fact]
    public async Task ARowOfTheAuditLogCannotBeChangedOrDeletedThroughTheContext()
    {
        var id = await _db.AddProbeAsync(_db.TenantA, "Logged");
        using var _ = TenantScope.For(_db.TenantA);
        await using var scope = _db.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
        var row = await db.Set<AuditLogEntry>().Include(r => r.Fields).SingleAsync(r => r.EntityId == id);

        db.Remove(row.Fields[0]);
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        db.ChangeTracker.Clear();

        db.Entry(row).State = EntityState.Deleted;
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }

    // After a save that did not complete in A's scope: the failed entities are let go, as a caller moving on would,
    // and a new probe is saved in B's scope on the same context. Only that probe's row is written, in B's log, and
    // nothing about the failed save is written anywhere.
    private async Task AssertTheNextSaveInBWritesOnlyItsOwnRowsAsync(FleetCheckDbContext db, params object[] failed)
    {
        foreach (var entity in failed)
        {
            db.Entry(entity).State = EntityState.Detached;
        }

        var before = (await AuditRows.AllAsync(_db.ConnectionString)).Select(r => r.Id).ToHashSet();
        var next = new AuditProbe("Saved in B");
        using (TenantScope.For(_db.TenantB))
        {
            db.Add(next);
            await db.SaveChangesAsync();
        }

        var written = (await AuditRows.AllAsync(_db.ConnectionString)).Where(r => !before.Contains(r.Id)).ToList();
        var row = Assert.Single(written);
        Assert.Equal((next.Id, "audit_log", _db.TenantB), (row.EntityId, row.Table, row.TenantId));
        Assert.All(row.Fields, f => Assert.Equal(_db.TenantB, f.TenantId));
    }

    private async Task RenameElsewhereAsync(Guid id, string name)
    {
        await using var scope = _db.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
        (await db.Set<AuditProbe>().SingleAsync(p => p.Id == id)).Rename(name);
        await db.SaveChangesAsync();
    }

    private async Task<AuditProbe?> ProbeOrNullAsync(Guid id)
    {
        using var _ = TenantScope.For(_db.TenantA);
        await using var scope = _db.Factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>().Set<AuditProbe>().SingleOrDefaultAsync(p => p.Id == id);
    }

    // A signed-in request as the access token describes it: the user, and its organisation unless a platform user.
    private static void SignIn(AsyncServiceScope scope, Guid userId, Guid? tenantId)
    {
        var claims = new List<Claim> { new(ClaimNames.Subject, userId.ToString()) };
        if (tenantId is not null)
        {
            claims.Add(new Claim(ClaimNames.TenantId, tenantId.Value.ToString()));
        }

        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Test")),
        };
    }

    /// <summary>Fails, while <see cref="FailWhen"/> is set, every command it matches, as a database error would.</summary>
    private sealed class FailingCommands : DbCommandInterceptor
    {
        public Func<DbCommand, bool>? FailWhen { get; set; }

        public Func<Exception> Throw { get; set; } = () => new InvalidOperationException("The test failed this command.");

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default) =>
            FailWhen?.Invoke(command) == true ? throw Throw() : ValueTask.FromResult(result);
    }
}
