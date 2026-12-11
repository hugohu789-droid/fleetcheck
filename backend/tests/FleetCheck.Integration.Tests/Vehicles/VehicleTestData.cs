using System.Net.Http.Json;
using FleetCheck.Application.Common;
using FleetCheck.Application.Vehicles;
using FleetCheck.Domain.Vehicles;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace FleetCheck.Integration.Tests.Vehicles;

/// <summary>Vehicles, records and readings written straight to an organisation, and reading the vehicles answers.</summary>
internal static class VehicleTestData
{
    /// <summary>Adds a vehicle to the organisation, inside its tenant scope; returns its ID.</summary>
    public static async Task<Guid> AddVehicleAsync(
        ApiFactory factory,
        Guid tenantId,
        string plate,
        string make = "Toyota",
        string model = "Hilux",
        OperationalStatus status = OperationalStatus.InService,
        string jurisdiction = Jurisdictions.NewZealand)
    {
        var vehicle = new Vehicle(
            plate, "JTDKB20U403456789", make, model, 2021, jurisdiction, VehicleUse.Commercial, 3_210, FuelType.Diesel,
            new DateOnly(2021, 5, 3), new DateOnly(2021, 4, 1), status);
        await SaveAsync(factory, tenantId, vehicle);
        return vehicle.Id;
    }

    public static Task AddRecordAsync(ApiFactory factory, Guid tenantId, ComplianceRecord record) => SaveAsync(factory, tenantId, record);

    public static Task AddReadingAsync(ApiFactory factory, Guid tenantId, Guid vehicleId, int readingKm, DateTimeOffset recordedAt) =>
        SaveAsync(factory, tenantId, new OdometerReading(vehicleId, readingKm, recordedAt, OdometerSource.Manual));

    public static async Task<PagedResponse<VehicleSummaryResponse>> ReadPageAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<PagedResponse<VehicleSummaryResponse>>()
        ?? throw new InvalidOperationException("No body in the vehicles response.");

    public static async Task<VehicleResponse> ReadVehicleAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<VehicleResponse>()
        ?? throw new InvalidOperationException("No body in the vehicle response.");

    private static async Task SaveAsync(ApiFactory factory, Guid tenantId, object entity)
    {
        using var _ = TenantScope.For(tenantId);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
        db.Add(entity);
        await db.SaveChangesAsync();
    }
}
