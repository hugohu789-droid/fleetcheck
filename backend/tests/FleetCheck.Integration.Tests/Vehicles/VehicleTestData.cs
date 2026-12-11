using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using FleetCheck.Application.Common;
using FleetCheck.Application.Compliance;
using FleetCheck.Application.Vehicles;
using FleetCheck.Domain.Vehicles;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FleetCheck.Integration.Tests.Vehicles;

/// <summary>
/// Vehicles, records and readings written straight to an organisation, and reading the vehicles answers. Each write
/// then recalculates the organisation's due items, as the API's own writes do (FR-C5).
/// </summary>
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

    /// <summary>
    /// A full, valid body for <c>POST /api/vehicles</c>; a test changes or removes fields. With a
    /// <paramref name="rowVersion"/> and no status it is a body for <c>PUT /api/vehicles/{id}</c>.
    /// </summary>
    public static JsonObject VehicleBody(string plate = "NEW1", uint? rowVersion = null) =>
        rowVersion is null
            ? new JsonObject
            {
                ["plate"] = plate,
                ["vin"] = "1HGCM82633A004352",
                ["make"] = "Toyota",
                ["model"] = "Hiace",
                ["year"] = 2023,
                ["jurisdictionCode"] = "NZ",
                ["use"] = "commercial",
                ["gvmKg"] = 3_300,
                ["fuelType"] = "diesel",
                ["firstRegisteredNz"] = "2023-02-01",
                ["firstRegisteredAnywhere"] = "2023-01-15",
                ["operationalStatus"] = "in_service",
            }
            : new JsonObject
            {
                ["plate"] = plate,
                ["vin"] = "1HGCM82633A004352",
                ["make"] = "Toyota",
                ["model"] = "Hiace",
                ["year"] = 2023,
                ["jurisdictionCode"] = "NZ",
                ["use"] = "commercial",
                ["gvmKg"] = 3_300,
                ["fuelType"] = "diesel",
                ["firstRegisteredNz"] = "2023-02-01",
                ["firstRegisteredAnywhere"] = "2023-01-15",
                ["rowVersion"] = rowVersion,
            };

    /// <summary>A request with a JSON body and the given token (none when null); the caller disposes the response.</summary>
    public static async Task<HttpResponseMessage> SendAsync(HttpClient client, string? token, HttpMethod method, string path, JsonNode body)
    {
        using var request = new HttpRequestMessage(method, new Uri(path, UriKind.Relative))
        {
            Content = new StringContent(body.ToJsonString(), System.Text.Encoding.UTF8, "application/json"),
        };
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return await client.SendAsync(request);
    }

    /// <summary>The vehicle as the database holds it now, read in the organisation's scope, with its row version.</summary>
    public static async Task<(Vehicle Vehicle, uint RowVersion, int Records, int Readings)> LoadAsync(ApiFactory factory, Guid tenantId, Guid id)
    {
        using var _ = TenantScope.For(tenantId);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
        var row = await db.Set<Vehicle>().AsNoTracking()
            .Where(v => v.Id == id)
            .Select(v => new { Vehicle = v, RowVersion = EF.Property<uint>(v, "RowVersion") })
            .SingleAsync();
        var records = await db.Set<ComplianceRecord>().CountAsync(r => r.VehicleId == id);
        var readings = await db.Set<OdometerReading>().CountAsync(r => r.VehicleId == id);
        return (row.Vehicle, row.RowVersion, records, readings);
    }

    private static async Task SaveAsync(ApiFactory factory, Guid tenantId, object entity)
    {
        using var _ = TenantScope.For(tenantId);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
        db.Add(entity);
        await db.SaveChangesAsync();
        await scope.ServiceProvider.GetRequiredService<IComplianceRecalculation>().RecalculateOrganisationAsync(CancellationToken.None);
    }
}
