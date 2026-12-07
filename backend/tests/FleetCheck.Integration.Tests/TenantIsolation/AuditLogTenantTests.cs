using FleetCheck.Application.Common;
using FleetCheck.Domain.Logs;
using FleetCheck.Infrastructure.Persistence;
using FleetCheck.Integration.Tests.Logs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FleetCheck.Integration.Tests.TenantIsolation;

/// <summary>
/// SPEC 7.1 and FR-L1 for the audit log: a change is recorded only in the organisation whose scope made it, an
/// organisation's scope reads only its own audit rows, and a forged change to another organisation's record
/// writes nothing, now or in a later save. The strongest forgery carries the current organisation's own tenant ID
/// with the other organisation's record ID and that record's real row version.
/// </summary>
public sealed class AuditLogTenantTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private AuditProbeDatabase _db = null!; // Set in InitializeAsync, which xUnit runs before each test.
    private Guid _probeA;
    private Guid _probeB;

    public async Task InitializeAsync()
    {
        _db = await AuditProbeDatabase.CreateAsync(postgres, "audit_log_tenant_tests");
        _probeA = await _db.AddProbeAsync(_db.TenantA, "A's probe");
        _probeB = await _db.AddProbeAsync(_db.TenantB, "B's probe");
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    [Fact]
    public async Task EachOrganisationsChangeIsRecordedOnlyInItsOwnLog()
    {
        var a = Assert.Single(await AuditRows.OfEntityAsync(_db.ConnectionString, _probeA));
        var b = Assert.Single(await AuditRows.OfEntityAsync(_db.ConnectionString, _probeB));

        Assert.Equal(("audit_log", _db.TenantA), (a.Table, a.TenantId));
        Assert.All(a.Fields, f => Assert.Equal(_db.TenantA, f.TenantId));
        Assert.Equal(("audit_log", _db.TenantB), (b.Table, b.TenantId));
        Assert.All(b.Fields, f => Assert.Equal(_db.TenantB, f.TenantId));
    }

    [Fact]
    public async Task AnOrganisationsScopeReadsOnlyItsOwnAuditRows()
    {
        using var _ = TenantScope.For(_db.TenantA);
        await using var scope = _db.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();

        Assert.Equal([_probeA], await db.Set<AuditLogEntry>().Select(r => r.EntityId).ToListAsync());
        Assert.All(await db.Set<AuditLogField>().ToListAsync(), f => Assert.Equal(_db.TenantA, f.TenantId));
        Assert.NotEmpty(await db.Set<AuditLogField>().ToListAsync());
    }

    [Fact]
    public async Task AForgedChangeCarryingTheOtherOrganisationsTenantIdIsRefusedAndRecordsNothing()
    {
        var before = await AllAuditRowIdsAsync();
        using var _ = TenantScope.For(_db.TenantA);
        await using var scope = _db.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
        var forged = new AuditProbe("Overwritten by A");
        db.Entry(forged).Property(p => p.Id).CurrentValue = _probeB;
        db.Entry(forged).Property(p => p.TenantId).CurrentValue = _db.TenantB;
        db.Update(forged);

        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());

        Assert.Equal("B's probe", (await _db.StoredProbeAsync(_probeB)).Name);
        Assert.Equal(before, await AllAuditRowIdsAsync());
        await AssertANextSaveWritesOnlyItsOwnRowAsync(db, forged, before);
    }

    [Theory]
    [InlineData(EntityState.Modified)]
    [InlineData(EntityState.Deleted)]
    public async Task TheStrongestForgeryOfAnotherOrganisationsRecordFailsAndRecordsNothing(EntityState state)
    {
        // A's own tenant ID, B's record ID and B's record's real row version: TenantOwnershipInterceptor and the
        // audit interceptor both see A's tenant and let it through; the database matches tenant_id (a concurrency
        // token), finds no row, and the save fails as a conflict. The audit rows built for it must go with it.
        var stored = await _db.StoredProbeAsync(_probeB);
        var before = await AllAuditRowIdsAsync();
        using var _ = TenantScope.For(_db.TenantA);
        await using var scope = _db.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
        var forged = new AuditProbe("B's probe");
        db.Entry(forged).Property(p => p.Id).CurrentValue = _probeB;
        db.Entry(forged).Property(p => p.TenantId).CurrentValue = _db.TenantA;
        db.Attach(forged);
        db.Entry(forged).Property<uint>("RowVersion").OriginalValue = stored.RowVersion;
        if (state == EntityState.Modified)
        {
            forged.Rename("Overwritten by A");
        }
        else
        {
            db.Remove(forged);
        }

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => db.SaveChangesAsync());

        Assert.Equal(stored, await _db.StoredProbeAsync(_probeB));
        Assert.Equal(before, await AllAuditRowIdsAsync());
        await AssertANextSaveWritesOnlyItsOwnRowAsync(db, forged, before);
    }

    // The forged entity let go, a new probe saved in A's scope on the same context: exactly its own row is written.
    private async Task AssertANextSaveWritesOnlyItsOwnRowAsync(FleetCheckDbContext db, AuditProbe forged, HashSet<Guid> before)
    {
        db.Entry(forged).State = EntityState.Detached;
        var next = new AuditProbe("A's next probe");
        db.Add(next);
        await db.SaveChangesAsync();

        var written = (await AuditRows.AllAsync(_db.ConnectionString)).Where(r => !before.Contains(r.Id)).ToList();
        var row = Assert.Single(written);
        Assert.Equal((next.Id, _db.TenantA, "Created"), (row.EntityId, row.TenantId, row.Action));
    }

    private async Task<HashSet<Guid>> AllAuditRowIdsAsync() =>
        (await AuditRows.AllAsync(_db.ConnectionString)).Select(r => r.Id).ToHashSet();
}
