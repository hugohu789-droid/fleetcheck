using FleetCheck.Application.Common;
using FleetCheck.Application.Compliance;
using FleetCheck.Domain.Compliance;
using FleetCheck.Domain.Vehicles;
using FleetCheck.Infrastructure.Persistence;
using FleetCheck.Integration.Tests.Auth;
using FleetCheck.Integration.Tests.Vehicles;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FleetCheck.Integration.Tests.TenantIsolation;

/// <summary>
/// SPEC 7.1 rule 4 for the daily recalculation (specs/compliance-engine.md, Demo v1, criterion 7): run inside one
/// organisation's tenant scope, it changes that organisation's due items and leaves every row of the other untouched;
/// with no scope it refuses to run instead of recalculating everyone's.
/// </summary>
public sealed class DueItemTenantTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
{
    private readonly SettableBusinessDate _today = new(new DateOnly(2026, 12, 12));

    private ApiFactory _factory = null!; // Set in InitializeAsync, which xUnit runs before each test.
    private AuthTestData _data = null!; // As above.

    public async Task InitializeAsync()
    {
        _factory = new ApiFactory(postgres.ConnectionString, services => services.AddSingleton<IBusinessDate>(_today));
        _data = await AuthTestData.CreateAsync(_factory, postgres.ConnectionString);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task OneOrganisationsRecalculationLeavesTheOthersRowsUntouched()
    {
        // The same vehicle and the same WoF in each organisation: 31 days to go, so both are ok today.
        var a = await VehicleTestData.AddVehicleAsync(_factory, _data.TenantA, "KFT1");
        var b = await VehicleTestData.AddVehicleAsync(_factory, _data.TenantB, "KFT1");
        await VehicleTestData.AddRecordAsync(_factory, _data.TenantA, Wof(a));
        await VehicleTestData.AddRecordAsync(_factory, _data.TenantB, Wof(b));
        var bBefore = await DueItemsAsync(_data.TenantB);

        // A day later only A is recalculated: its WoF is now due soon; B's rows are exactly as they were.
        _today.Date = _today.Date.AddDays(1);
        int count;
        using (TenantScope.For(_data.TenantA))
        {
            await using var scope = _factory.Services.CreateAsyncScope();
            count = await scope.ServiceProvider.GetRequiredService<IComplianceRecalculation>().RecalculateOrganisationAsync(CancellationToken.None);
        }

        Assert.Equal(1, count);
        Assert.Equal(DueItemStatus.DueSoon, (await DueItemsAsync(_data.TenantA)).Single(d => d.Obligation == ObligationCode.Wof).Status);
        Assert.Equal(bBefore, await DueItemsAsync(_data.TenantB));
        Assert.Equal(DueItemStatus.Ok, bBefore.Single(d => d.Obligation == ObligationCode.Wof).Status);
    }

    [Fact]
    public async Task WithNoTenantScopeTheOrganisationRecalculationRefusesToRun()
    {
        await VehicleTestData.AddVehicleAsync(_factory, _data.TenantA, "KFT1");
        await using var scope = _factory.Services.CreateAsyncScope();
        var recalculation = scope.ServiceProvider.GetRequiredService<IComplianceRecalculation>();

        await Assert.ThrowsAsync<TenantContextMissingException>(() => recalculation.RecalculateOrganisationAsync(CancellationToken.None));
    }

    [Fact]
    public async Task TheDailyRunRecalculatesEachOrganisationInItsOwnScope()
    {
        var a = await VehicleTestData.AddVehicleAsync(_factory, _data.TenantA, "KFT1");
        var b = await VehicleTestData.AddVehicleAsync(_factory, _data.TenantB, "HBR1");
        await VehicleTestData.AddRecordAsync(_factory, _data.TenantA, Wof(a));
        await VehicleTestData.AddRecordAsync(_factory, _data.TenantB, Wof(b));

        _today.Date = _today.Date.AddDays(1);
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<IComplianceRecalculation>().RunDailyAsync(CancellationToken.None);
        }

        // Each organisation's items moved on, and each still holds only its own vehicle's items.
        var itemsA = await DueItemsAsync(_data.TenantA);
        var itemsB = await DueItemsAsync(_data.TenantB);
        Assert.All(itemsA, d => Assert.Equal(a, d.VehicleId));
        Assert.All(itemsB, d => Assert.Equal(b, d.VehicleId));
        Assert.Equal(DueItemStatus.DueSoon, itemsA.Single(d => d.Obligation == ObligationCode.Wof).Status);
        Assert.Equal(DueItemStatus.DueSoon, itemsB.Single(d => d.Obligation == ObligationCode.Wof).Status);
    }

    private static ComplianceRecord Wof(Guid vehicleId) =>
        new(vehicleId, ObligationCode.Wof, new DateOnly(2026, 1, 12), new DateOnly(2027, 1, 12), null, null, null);

    private async Task<List<(Guid Id, Guid VehicleId, ObligationCode Obligation, DueItemStatus Status, uint RowVersion)>> DueItemsAsync(Guid tenantId)
    {
        using var _ = TenantScope.For(tenantId);
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
        var rows = await db.Set<DueItem>()
            .AsNoTracking()
            .OrderBy(d => d.Id)
            .Select(d => new { d.Id, d.VehicleId, d.ObligationCode, d.Status, RowVersion = EF.Property<uint>(d, "RowVersion") })
            .ToListAsync();
        return rows.Select(r => (r.Id, r.VehicleId, r.ObligationCode, r.Status, r.RowVersion)).ToList();
    }

    /// <summary>A settable "today", the same in every time zone.</summary>
    private sealed class SettableBusinessDate(DateOnly date) : IBusinessDate
    {
        public DateOnly Date { get; set; } = date;

        public DateOnly Today => Date;

        public DateOnly TodayIn(string timeZone) => Date;
    }
}
