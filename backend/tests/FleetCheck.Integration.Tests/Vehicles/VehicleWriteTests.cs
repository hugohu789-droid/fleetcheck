using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using FleetCheck.Application.Common;
using FleetCheck.Domain.Vehicles;
using FleetCheck.Integration.Tests.Auth;
using FleetCheck.Integration.Tests.Users;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace FleetCheck.Integration.Tests.Vehicles;

/// <summary>
/// specs/vehicles.md, Demo v1, part 2: the Org Admin creates and edits vehicles, changes the operational status and
/// adds records and readings, with every field rule checked and named; a stale row version gets 409 row-changed; an
/// Org User and a platform user get 403 on every write. Each test has its own two organisations (<see cref="AuthTestData"/>).
/// </summary>
public sealed class VehicleWriteTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
{
    private readonly CapturingLoggerProvider _logs = new();
    private ApiFactory _factory = null!; // Set in InitializeAsync, which xUnit runs before each test.
    private HttpClient _client = null!; // As above.
    private AuthTestData _data = null!; // As above.
    private string _token = null!; // As above: the Org Admin of A.

    public async Task InitializeAsync()
    {
        _factory = new ApiFactory(postgres.ConnectionString, services => services.AddSingleton<ILoggerProvider>(_logs));
        _client = _factory.CreateClient();
        _data = await AuthTestData.CreateAsync(_factory, postgres.ConnectionString);
        _token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task TheOrgAdminCreatesAVehicleAndGetsItWithItsAddress()
    {
        var body = VehicleTestData.VehicleBody(" new 1 ");
        body["make"] = "  Toyota ";
        body["vin"] = "   ";
        body["firstRegisteredNz"] = null;

        using var response = await PostAsync("/api/vehicles", body);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var vehicle = await VehicleTestData.ReadVehicleAsync(response);
        Assert.Equal($"/api/vehicles/{vehicle.Id}", response.Headers.Location?.AbsolutePath);

        // Trimmed, plate upper case, a blank optional field none (part 2).
        Assert.Equal(
            ("NEW 1", null, "Toyota", "Hiace", 2023, "NZ", "commercial", 3_300, "diesel"),
            (vehicle.Plate, vehicle.Vin, vehicle.Make, vehicle.Model, vehicle.Year, vehicle.JurisdictionCode, vehicle.Use, vehicle.GvmKg, vehicle.FuelType));
        Assert.Equal((null, new DateOnly(2023, 1, 15), "in_service"), (vehicle.FirstRegisteredNz, vehicle.FirstRegisteredAnywhere, vehicle.OperationalStatus));
        Assert.Empty(vehicle.Records);
        Assert.Null(vehicle.Odometer);

        var stored = await VehicleTestData.LoadAsync(_factory, _data.TenantA, vehicle.Id);
        Assert.Equal(("NEW 1", vehicle.RowVersion), (stored.Vehicle.Plate, stored.RowVersion));
    }

    [Theory]
    [InlineData("in_service")]
    [InlineData("off_road")]
    public async Task AVehicleStartsInServiceOrOffTheRoad(string status)
    {
        var body = VehicleTestData.VehicleBody();
        body["operationalStatus"] = status;

        using var response = await PostAsync("/api/vehicles", body);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(status, (await VehicleTestData.ReadVehicleAsync(response)).OperationalStatus);
    }

    public static TheoryData<string, JsonNode?> BrokenCreateFields => new()
    {
        { "plate", null },
        { "plate", "  " },
        { "plate", "ABCDEFGHIJK" },
        { "vin", "1HGCM82633A00435" },
        { "vin", "1HGCM82633A0043521" },
        { "make", null },
        { "make", "" },
        { "make", new string('m', 51) },
        { "model", " " },
        { "model", new string('m', 51) },
        { "year", null },
        { "year", 1899 },
        { "jurisdictionCode", "AU-VIC" },
        { "jurisdictionCode", "nz" },
        { "jurisdictionCode", null },
        { "use", "business" },
        { "use", null },
        { "gvmKg", 0 },
        { "gvmKg", 100_001 },
        { "gvmKg", null },
        { "fuelType", "lpg" },
        { "fuelType", null },
        { "operationalStatus", "archived" },
        { "operationalStatus", "parked" },
        { "operationalStatus", null },
    };

    [Theory]
    [MemberData(nameof(BrokenCreateFields))]
    public async Task ACreateBreakingAFieldRuleIs400NamingThatFieldAndAddsNothing(string field, JsonNode? value)
    {
        var body = VehicleTestData.VehicleBody();
        body[field] = value;

        using var response = await PostAsync("/api/vehicles", body);

        await AssertFieldErrorAsync(response, field);
        Assert.Equal(0, await CountAsync());
    }

    [Fact]
    public async Task TheYearRunsFrom1900ToNextYear()
    {
        var nextYear = _factory.Services.GetRequiredService<IBusinessDate>().Today.Year + 1;

        foreach (var (year, plate) in new[] { (1900, "OLD1"), (nextYear, "NEXT1") })
        {
            var body = VehicleTestData.VehicleBody(plate);
            body["year"] = year;
            using var created = await PostAsync("/api/vehicles", body);
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        }

        var tooNew = VehicleTestData.VehicleBody("LATE1");
        tooNew["year"] = nextYear + 1;
        using var response = await PostAsync("/api/vehicles", tooNew);
        await AssertFieldErrorAsync(response, "year");
    }

    [Theory]
    [InlineData("abc123")] // The same plate, another case.
    [InlineData(" ABC123 ")] // With spaces around it.
    public async Task APlateAlreadyUsedInTheOrganisationIs400OnPlate(string plate)
    {
        await VehicleTestData.AddVehicleAsync(_factory, _data.TenantA, "ABC123");

        using var response = await PostAsync("/api/vehicles", VehicleTestData.VehicleBody(plate));

        await AssertFieldErrorAsync(response, "plate");
        Assert.Equal(1, await CountAsync());
    }

    [Fact]
    public async Task AnArchivedVehicleStillHoldsItsPlate()
    {
        await VehicleTestData.AddVehicleAsync(_factory, _data.TenantA, "ARC1", status: OperationalStatus.Archived);

        using var response = await PostAsync("/api/vehicles", VehicleTestData.VehicleBody("ARC1"));

        await AssertFieldErrorAsync(response, "plate");
    }

    [Fact]
    public async Task TheOrgAdminEditsTheFactsWithTheVersionTheyRead()
    {
        var id = await VehicleTestData.AddVehicleAsync(_factory, _data.TenantA, "KFT202", status: OperationalStatus.OffRoad);
        var before = await VehicleTestData.LoadAsync(_factory, _data.TenantA, id);
        var body = VehicleTestData.VehicleBody(" kft 2 ", before.RowVersion);
        body["jurisdictionCode"] = "AU-NSW";
        body["notes"] = "ignored"; // Not a field of the request.

        using var response = await PutAsync(id, body);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var vehicle = await VehicleTestData.ReadVehicleAsync(response);
        Assert.Equal(("KFT 2", "Hiace", "AU-NSW", "1HGCM82633A004352"), (vehicle.Plate, vehicle.Model, vehicle.JurisdictionCode, vehicle.Vin));

        // The status is changed on its own, never by an edit.
        Assert.Equal("off_road", vehicle.OperationalStatus);
        Assert.NotEqual(before.RowVersion, vehicle.RowVersion);
        Assert.Equal(vehicle.RowVersion, (await VehicleTestData.LoadAsync(_factory, _data.TenantA, id)).RowVersion);
    }

    [Fact]
    public async Task AVehicleKeepsItsOwnPlateOnAnEdit()
    {
        var id = await VehicleTestData.AddVehicleAsync(_factory, _data.TenantA, "SAME1");
        var version = (await VehicleTestData.LoadAsync(_factory, _data.TenantA, id)).RowVersion;

        using var response = await PutAsync(id, VehicleTestData.VehicleBody("same1", version));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task AnEditToAnotherVehiclesPlateIs400OnPlateAndChangesNothing()
    {
        await VehicleTestData.AddVehicleAsync(_factory, _data.TenantA, "TAKEN1");
        var id = await VehicleTestData.AddVehicleAsync(_factory, _data.TenantA, "MINE1");
        var before = await VehicleTestData.LoadAsync(_factory, _data.TenantA, id);

        using var response = await PutAsync(id, VehicleTestData.VehicleBody("taken1", before.RowVersion));

        await AssertFieldErrorAsync(response, "plate");
        var after = await VehicleTestData.LoadAsync(_factory, _data.TenantA, id);
        Assert.Equal(("MINE1", before.RowVersion), (after.Vehicle.Plate, after.RowVersion));
    }

    public static TheoryData<string, JsonNode?> BrokenUpdateFields => new()
    {
        { "plate", "" },
        { "vin", "SHORT" },
        { "model", null },
        { "year", 1899 },
        { "gvmKg", 100_001 },
        { "use", "private hire" },
        { "rowVersion", null },
    };

    [Theory]
    [MemberData(nameof(BrokenUpdateFields))]
    public async Task AnEditBreakingAFieldRuleIs400NamingThatFieldAndChangesNothing(string field, JsonNode? value)
    {
        var id = await VehicleTestData.AddVehicleAsync(_factory, _data.TenantA, "KEEP1");
        var before = await VehicleTestData.LoadAsync(_factory, _data.TenantA, id);
        var body = VehicleTestData.VehicleBody("EDIT1", before.RowVersion);
        body[field] = value;

        using var response = await PutAsync(id, body);

        await AssertFieldErrorAsync(response, field);
        Assert.Equal(before.RowVersion, (await VehicleTestData.LoadAsync(_factory, _data.TenantA, id)).RowVersion);
    }

    [Fact]
    public async Task AStaleVersionIsAConflictOnEditAndStatusAndChangesNothing()
    {
        var id = await VehicleTestData.AddVehicleAsync(_factory, _data.TenantA, "OLD1");
        var read = (await VehicleTestData.LoadAsync(_factory, _data.TenantA, id)).RowVersion;
        using (var first = await PutAsync(id, VehicleTestData.VehicleBody("FIRST1", read)))
        {
            Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        }

        var current = await VehicleTestData.LoadAsync(_factory, _data.TenantA, id);

        // The same unchanged body with the old version: still a conflict, though nothing would change.
        using var edit = await PutAsync(id, VehicleTestData.VehicleBody("FIRST1", read));
        using var status = await PostAsync($"/api/vehicles/{id}/status", new JsonObject { ["operationalStatus"] = "off_road", ["rowVersion"] = read });

        foreach (var response in new[] { edit, status })
        {
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            var problem = await UserCalls.ReadJsonAsync(response);
            Assert.Equal("urn:fleetcheck:problem:row-changed", problem.GetProperty("type").GetString());
        }

        var after = await VehicleTestData.LoadAsync(_factory, _data.TenantA, id);
        Assert.Equal(("FIRST1", OperationalStatus.InService, current.RowVersion), (after.Vehicle.Plate, after.Vehicle.OperationalStatus, after.RowVersion));
    }

    [Theory]
    [InlineData(OperationalStatus.InService, "off_road")]
    [InlineData(OperationalStatus.OffRoad, "in_service")]
    [InlineData(OperationalStatus.InService, "archived")]
    [InlineData(OperationalStatus.Archived, "in_service")]
    public async Task TheOrgAdminChangesTheOperationalStatus(OperationalStatus from, string to)
    {
        // Every vehicle is road legal until task 3 calculates due items, so in service is never refused yet; the
        // refusal itself is a Domain rule (Domain.Tests, VehicleTests).
        var id = await VehicleTestData.AddVehicleAsync(_factory, _data.TenantA, "STAT1", status: from);
        var before = await VehicleTestData.LoadAsync(_factory, _data.TenantA, id);

        using var response = await PostAsync($"/api/vehicles/{id}/status", new JsonObject { ["operationalStatus"] = to, ["rowVersion"] = before.RowVersion });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var vehicle = await VehicleTestData.ReadVehicleAsync(response);
        Assert.Equal(to, vehicle.OperationalStatus);
        Assert.NotEqual(before.RowVersion, vehicle.RowVersion);
    }

    [Theory]
    [InlineData("operationalStatus", "scrapped")]
    [InlineData("operationalStatus", null)]
    [InlineData("rowVersion", null)]
    public async Task AStatusChangeBreakingAFieldRuleIs400NamingThatField(string field, string? value)
    {
        var id = await VehicleTestData.AddVehicleAsync(_factory, _data.TenantA, "STAT2");
        var body = new JsonObject
        {
            ["operationalStatus"] = "off_road",
            ["rowVersion"] = (await VehicleTestData.LoadAsync(_factory, _data.TenantA, id)).RowVersion,
        };
        body[field] = value;

        using var response = await PostAsync($"/api/vehicles/{id}/status", body);

        await AssertFieldErrorAsync(response, field);
    }

    [Fact]
    public async Task ANewRecordShowsAtTheTopOfTheHistory()
    {
        var id = await VehicleTestData.AddVehicleAsync(_factory, _data.TenantA, "REC1");
        await VehicleTestData.AddRecordAsync(_factory, _data.TenantA, new ComplianceRecord(
            id, ObligationCode.Wof, new DateOnly(2025, 12, 1), new DateOnly(2026, 6, 1), null, null, null));

        using var response = await PostAsync($"/api/vehicles/{id}/records", new JsonObject
        {
            ["obligationCode"] = "wof",
            ["issuedOn"] = "2026-06-01",
            ["expiryDate"] = "2026-12-01",
            ["certificateNumber"] = "  W123 ",
            ["notes"] = " ",
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal($"/api/vehicles/{id}", response.Headers.Location?.AbsolutePath);
        var vehicle = await VehicleTestData.ReadVehicleAsync(response);
        Assert.Equal(2, vehicle.Records.Count);
        var record = vehicle.Records[0];
        Assert.Equal(
            ("wof", new DateOnly(2026, 6, 1), (DateOnly?)new DateOnly(2026, 12, 1), (int?)null, "W123", (string?)null),
            (record.ObligationCode, record.IssuedOn, record.ExpiryDate, record.EndOdometerKm, record.CertificateNumber, record.Notes));
    }

    [Fact]
    public async Task ARucLicenceHasAnEndReadingAndNoExpiry()
    {
        var id = await VehicleTestData.AddVehicleAsync(_factory, _data.TenantA, "RUC1");

        using var response = await PostAsync($"/api/vehicles/{id}/records", new JsonObject
        {
            ["obligationCode"] = "ruc",
            ["issuedOn"] = "2026-11-20",
            ["endOdometerKm"] = 160_000,
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var record = Assert.Single((await VehicleTestData.ReadVehicleAsync(response)).Records);
        Assert.Equal(("ruc", (DateOnly?)null, (int?)160_000), (record.ObligationCode, record.ExpiryDate, record.EndOdometerKm));
    }

    [Fact]
    public async Task ARecordExpiringOnItsIssueDayIsTaken()
    {
        var id = await VehicleTestData.AddVehicleAsync(_factory, _data.TenantA, "SAMEDAY");

        using var response = await PostAsync($"/api/vehicles/{id}/records", new JsonObject
        {
            ["obligationCode"] = "rego",
            ["issuedOn"] = "2026-11-20",
            ["expiryDate"] = "2026-11-20",
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    public static TheoryData<string, JsonObject> BrokenRecords => new()
    {
        { "obligationCode", Record("nsw_safety", "2026-01-01", "2027-01-01", null) },
        { "obligationCode", Record(null, "2026-01-01", "2027-01-01", null) },
        { "issuedOn", Record("wof", null, "2027-01-01", null) },
        { "expiryDate", Record("wof", "2026-01-01", null, null) },
        { "expiryDate", Record("cof", "2026-01-01", "2025-12-31", null) },
        { "endOdometerKm", Record("rego", "2026-01-01", "2027-01-01", 100_000) },
        { "endOdometerKm", Record("ruc", "2026-01-01", null, null) },
        { "endOdometerKm", Record("ruc", "2026-01-01", null, -1) },
        { "endOdometerKm", Record("ruc", "2026-01-01", null, 2_000_001) },
        { "expiryDate", Record("ruc", "2026-01-01", "2027-01-01", 100_000) },
        { "certificateNumber", Record("wof", "2026-01-01", "2027-01-01", null, certificate: new string('c', 51)) },
        { "notes", Record("wof", "2026-01-01", "2027-01-01", null, notes: new string('n', 1001)) },
    };

    [Theory]
    [MemberData(nameof(BrokenRecords))]
    public async Task ARecordBreakingAFieldRuleIs400NamingThatFieldAndAddsNothing(string field, JsonObject body)
    {
        var id = await VehicleTestData.AddVehicleAsync(_factory, _data.TenantA, "BAD1");

        using var response = await PostAsync($"/api/vehicles/{id}/records", body);

        await AssertFieldErrorAsync(response, field);
        Assert.Equal(0, (await VehicleTestData.LoadAsync(_factory, _data.TenantA, id)).Records);
    }

    [Fact]
    public async Task TheLongestCertificateNumberAndNotesAreTakenAfterTrimming()
    {
        var id = await VehicleTestData.AddVehicleAsync(_factory, _data.TenantA, "LONG1");

        using var response = await PostAsync(
            $"/api/vehicles/{id}/records",
            Record("wof", "2026-01-01", "2027-01-01", null, certificate: $" {new string('c', 50)} ", notes: $" {new string('n', 1000)} "));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task ANewReadingShowsAtTheTopAndAsTheOdometer()
    {
        var id = await VehicleTestData.AddVehicleAsync(_factory, _data.TenantA, "ODO1");
        await VehicleTestData.AddReadingAsync(_factory, _data.TenantA, id, 150_000, new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero));

        using var response = await PostAsync($"/api/vehicles/{id}/odometer-readings", new JsonObject { ["readingKm"] = 150_420 });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal($"/api/vehicles/{id}", response.Headers.Location?.AbsolutePath);
        var vehicle = await VehicleTestData.ReadVehicleAsync(response);
        Assert.Equal([150_420, 150_000], vehicle.OdometerReadings.Select(r => r.ReadingKm));
        Assert.Equal((150_420, "manual"), (vehicle.Odometer?.ReadingKm, vehicle.Odometer?.Source));
    }

    [Fact]
    public async Task TheSameReadingAgainIsTaken()
    {
        var id = await VehicleTestData.AddVehicleAsync(_factory, _data.TenantA, "ODO2");
        await VehicleTestData.AddReadingAsync(_factory, _data.TenantA, id, 150_000, new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero));

        using var response = await PostAsync($"/api/vehicles/{id}/odometer-readings", new JsonObject { ["readingKm"] = 150_000 });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task AReadingLowerThanTheLatestIs400OnReadingKmAndAddsNothing()
    {
        var id = await VehicleTestData.AddVehicleAsync(_factory, _data.TenantA, "ODO3");

        // The latest is the newest, not the highest ever stored: here the older reading is higher (data from before
        // the rule), and a reading between the two is taken.
        await VehicleTestData.AddReadingAsync(_factory, _data.TenantA, id, 160_000, new DateTimeOffset(2026, 10, 1, 0, 0, 0, TimeSpan.Zero));
        await VehicleTestData.AddReadingAsync(_factory, _data.TenantA, id, 150_000, new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero));

        using var lower = await PostAsync($"/api/vehicles/{id}/odometer-readings", new JsonObject { ["readingKm"] = 149_999 });

        await AssertFieldErrorAsync(lower, "readingKm");
        Assert.Single(_logs.Messages, $"Odometer reading of vehicle {id} refused: 149999 km is lower than the latest, 150000 km");
        Assert.Equal(2, (await VehicleTestData.LoadAsync(_factory, _data.TenantA, id)).Readings);

        using var between = await PostAsync($"/api/vehicles/{id}/odometer-readings", new JsonObject { ["readingKm"] = 155_000 });
        Assert.Equal(HttpStatusCode.Created, between.StatusCode);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(2_000_001)]
    [InlineData(null)]
    public async Task AReadingOutsideItsRangeIs400OnReadingKm(int? readingKm)
    {
        var id = await VehicleTestData.AddVehicleAsync(_factory, _data.TenantA, "ODO4");

        using var response = await PostAsync($"/api/vehicles/{id}/odometer-readings", new JsonObject { ["readingKm"] = readingKm });

        await AssertFieldErrorAsync(response, "readingKm");
    }

    [Fact]
    public async Task TwoReadingsAtOnceAreBothCheckedAgainstTheLatest()
    {
        // The vehicle row is locked while a reading is checked and added, so the second sees the first. The test holds
        // that lock until both requests wait for it, the higher reading first; PostgreSQL lets them go in that order.
        var id = await VehicleTestData.AddVehicleAsync(_factory, _data.TenantA, "ODO5");
        await using var holder = new NpgsqlConnection(postgres.ConnectionString);
        await holder.OpenAsync();
        await using var transaction = await holder.BeginTransactionAsync();
        await using (var lockRow = new NpgsqlCommand("SELECT id FROM vehicle WHERE id = @id FOR UPDATE", holder, transaction))
        {
            lockRow.Parameters.AddWithValue("id", id);
            await lockRow.ExecuteScalarAsync();
        }

        var high = PostAsync($"/api/vehicles/{id}/odometer-readings", new JsonObject { ["readingKm"] = 2_000 });
        await TestDatabases.WaitForLockWaitsAsync(postgres.ConnectionString, "FROM vehicle WHERE id");
        var low = PostAsync($"/api/vehicles/{id}/odometer-readings", new JsonObject { ["readingKm"] = 1_000 });
        await TestDatabases.WaitForLockWaitsAsync(postgres.ConnectionString, "FROM vehicle WHERE id", count: 2);
        await transaction.CommitAsync();
        using var highResponse = await high;
        using var lowResponse = await low;

        Assert.Equal(HttpStatusCode.Created, highResponse.StatusCode);
        await AssertFieldErrorAsync(lowResponse, "readingKm");
        Assert.Equal(1, (await VehicleTestData.LoadAsync(_factory, _data.TenantA, id)).Readings);
    }

    [Theory]
    [InlineData("PUT", "")]
    [InlineData("POST", "/status")]
    [InlineData("POST", "/records")]
    [InlineData("POST", "/odometer-readings")]
    public async Task AMadeUpVehicleIs404(string method, string suffix)
    {
        using var response = await VehicleTestData.SendAsync(
            _client, _token, new HttpMethod(method), $"/api/vehicles/{Guid.CreateVersion7()}{suffix}", ValidBody(suffix, rowVersion: 1));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("POST", "")]
    [InlineData("PUT", "/{id}")]
    [InlineData("POST", "/{id}/status")]
    [InlineData("POST", "/{id}/records")]
    [InlineData("POST", "/{id}/odometer-readings")]
    public async Task AnOrgUserAndAPlatformUserGet403OnEveryWriteAndNothingChanges(string method, string path)
    {
        // An Org User has vehicle_record:write, but only for vehicles assigned to them (DriverTests); this one is not.
        var id = await VehicleTestData.AddVehicleAsync(_factory, _data.TenantA, "ONE1");
        var before = await VehicleTestData.LoadAsync(_factory, _data.TenantA, id);
        var suffix = path.Replace("/{id}", "", StringComparison.Ordinal);

        foreach (var account in new[] { _data.OrgUserA, _data.SuperAdmin })
        {
            var token = await AuthTestData.SignInAsync(_client, account);
            using var response = await VehicleTestData.SendAsync(
                _client, token, new HttpMethod(method), "/api/vehicles" + path.Replace("{id}", id.ToString(), StringComparison.Ordinal),
                path == "" ? VehicleTestData.VehicleBody("ONE2") : ValidBody(suffix, before.RowVersion));
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        var after = await VehicleTestData.LoadAsync(_factory, _data.TenantA, id);
        Assert.Equal((before.RowVersion, 0, 0, 1), (after.RowVersion, after.Records, after.Readings, await CountAsync()));
    }

    [Theory]
    [InlineData("POST", "")]
    [InlineData("PUT", "/{id}")]
    [InlineData("POST", "/{id}/status")]
    [InlineData("POST", "/{id}/records")]
    [InlineData("POST", "/{id}/odometer-readings")]
    public async Task EveryWriteWithoutATokenIs401(string method, string path)
    {
        var id = Guid.CreateVersion7();
        var suffix = path.Replace("/{id}", "", StringComparison.Ordinal);

        using var response = await VehicleTestData.SendAsync(
            _client, null, new HttpMethod(method), "/api/vehicles" + path.Replace("{id}", id.ToString(), StringComparison.Ordinal),
            path == "" ? VehicleTestData.VehicleBody() : ValidBody(suffix, 1));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    /// <summary>A valid body for the write at <paramref name="suffix"/> after <c>/api/vehicles/{id}</c>.</summary>
    internal static JsonObject ValidBody(string suffix, uint rowVersion) => suffix switch
    {
        "" => VehicleTestData.VehicleBody("EDITED1", rowVersion),
        "/status" => new JsonObject { ["operationalStatus"] = "off_road", ["rowVersion"] = rowVersion },
        "/records" => Record("wof", "2026-06-01", "2026-12-01", null),
        "/odometer-readings" => new JsonObject { ["readingKm"] = 1_000 },
        _ => throw new ArgumentException($"No write at {suffix}.", nameof(suffix)),
    };

    private static JsonObject Record(string? code, string? issuedOn, string? expiryDate, int? endOdometerKm, string? certificate = null, string? notes = null) => new()
    {
        ["obligationCode"] = code,
        ["issuedOn"] = issuedOn,
        ["expiryDate"] = expiryDate,
        ["endOdometerKm"] = endOdometerKm,
        ["certificateNumber"] = certificate,
        ["notes"] = notes,
    };

    private Task<HttpResponseMessage> PostAsync(string path, JsonNode body) =>
        VehicleTestData.SendAsync(_client, _token, HttpMethod.Post, path, body);

    private Task<HttpResponseMessage> PutAsync(Guid id, JsonNode body) =>
        VehicleTestData.SendAsync(_client, _token, HttpMethod.Put, $"/api/vehicles/{id}", body);

    private async Task<int> CountAsync()
    {
        using var response = await UserCalls.GetAsync(_client, _token, "/api/vehicles?pageSize=100&operationalStatus=in_service");
        var inService = (await VehicleTestData.ReadPageAsync(response)).Total;
        using var offRoad = await UserCalls.GetAsync(_client, _token, "/api/vehicles?pageSize=100&operationalStatus=off_road");
        using var archived = await UserCalls.GetAsync(_client, _token, "/api/vehicles?pageSize=100&operationalStatus=archived");
        return inService + (await VehicleTestData.ReadPageAsync(offRoad)).Total + (await VehicleTestData.ReadPageAsync(archived)).Total;
    }

    private static async Task AssertFieldErrorAsync(HttpResponseMessage response, string field)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await UserCalls.ReadJsonAsync(response)).GetProperty("errors");
        Assert.Equal([field], errors.EnumerateObject().Select(e => e.Name));
    }
}
