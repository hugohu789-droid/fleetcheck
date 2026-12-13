using System.Net;
using System.Net.Http.Json;
using FleetCheck.Application.Auth;
using FleetCheck.Application.Authorization;
using FleetCheck.Application.Files;
using FleetCheck.Application.LogEntries;
using FleetCheck.Application.Organisations;
using FleetCheck.Application.Vehicles;
using FleetCheck.Domain.Attachments;
using FleetCheck.Integration.Tests.Auth;
using FleetCheck.Integration.Tests.Drivers;
using FleetCheck.Integration.Tests.Vehicles;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

namespace FleetCheck.Integration.Tests.Files;

/// <summary>
/// specs/maintenance-and-usage.md, "Vehicle log", task 3, criteria 1 to 4 and 6. Criterion 5 is in
/// <c>TenantIsolation/FileTenantTests</c>; making a photo smaller is the page's (Vitest).
/// </summary>
public sealed class FileTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
{
    private const string _disabled = "urn:fleetcheck:problem:files-disabled";

    private readonly FileTestData _files = new();
    private readonly CapturingLoggerProvider _logs = new();
    private ApiFactory _factory = null!; // Set in InitializeAsync, which xUnit runs before each test.
    private HttpClient _client = null!; // As above.
    private AuthTestData _data = null!; // As above.
    private DriverCalls _admin = null!; // As above: the Org Admin of A.
    private DriverCalls _driver = null!; // As above: Mia, a driver of A with the vehicle below.
    private TestAccount _mia = null!; // As above.
    private VehicleAssignment _assigned = null!; // As above.
    private Guid _vehicle;

    public async Task InitializeAsync()
    {
        _factory = new ApiFactory(
            postgres.ConnectionString, services => services.AddSingleton<ILoggerProvider>(_logs), settings: _files.Settings);
        _client = _factory.CreateClient();
        _data = await AuthTestData.CreateAsync(_factory, postgres.ConnectionString);
        _admin = new DriverCalls(_client, await AuthTestData.SignInAsync(_client, _data.OrgAdminA));
        _mia = await AuthTestData.AddNamedAppUserAsync(_factory, _data.TenantA, "Mia Tane", SystemRoles.Driver);
        _vehicle = await VehicleTestData.AddVehicleAsync(_factory, _data.TenantA, "FILE1");
        var driver = await _admin.LinkAsync(await _admin.AddAsync("Mia"), _mia.Id);
        _assigned = new VehicleAssignment((await _admin.AssignAsync(_vehicle, driver.Id)).Id);
        _driver = new DriverCalls(_client, await AuthTestData.SignInAsync(_client, _mia));
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        _files.Dispose();
    }

    [Fact]
    public async Task PicturesOfAnEntryAndARecordAreOpenedAgainAfterARestartAndRemoved()
    {
        var entry = await AddEntryAsync(_driver);
        var record = await AddRecordAsync(_driver);

        var jpeg = await AddAsync(_driver, EntryFiles(entry), FileTestData.Jpeg, "../../receipt.jpg");
        var png = await AddAsync(_driver, RecordFiles(record), FileTestData.Png, "wof.png");

        Assert.Equal(("receipt.jpg", "image/jpeg", FileTestData.Jpeg.Length), (jpeg.FileName, jpeg.ContentType, jpeg.Size));
        Assert.Equal(("wof.png", "image/png"), (png.FileName, png.ContentType));
        Assert.Equal([jpeg], (await EntryAsync(_driver, entry)).Files);
        Assert.Equal([png], (await RecordAsync(_driver, record)).Files);

        // On disk by the organisation's ID and the file's own, whatever the request called it.
        Assert.Equal(new[] { $"{_data.TenantA}/{jpeg.Id}", $"{_data.TenantA}/{png.Id}" }.Order(StringComparer.Ordinal), _files.Kept);

        await using (var restarted = new ApiFactory(postgres.ConnectionString, settings: _files.Settings))
        {
            using var client = restarted.CreateClient();
            var driver = new DriverCalls(client, await AuthTestData.SignInAsync(client, _mia));
            using var opened = await driver.SendAsync(HttpMethod.Get, $"/api/files/{jpeg.Id}");
            Assert.Equal(HttpStatusCode.OK, opened.StatusCode);
            Assert.Equal(FileTestData.Jpeg, await opened.Content.ReadAsByteArrayAsync());
            Assert.Equal(("image/jpeg", "nosniff"), (opened.Content.Headers.ContentType?.MediaType, opened.Headers.GetValues("X-Content-Type-Options").Single()));
            Assert.True(opened.Headers.CacheControl?.NoStore);
        }

        foreach (var file in new[] { jpeg, png })
        {
            Assert.Equal(HttpStatusCode.NoContent, await RemoveAsync(_driver, file));
            Assert.Equal(HttpStatusCode.NotFound, await OpenAsync(_driver, file));
            Assert.Equal(HttpStatusCode.NotFound, await RemoveAsync(_driver, file));
        }

        Assert.Empty((await EntryAsync(_driver, entry)).Files);
        Assert.Empty((await RecordAsync(_driver, record)).Files);
    }

    [Fact]
    public async Task WithNoPathTheEndpointsAre404AndEverythingElseWorks()
    {
        await using var off = new ApiFactory(postgres.ConnectionString);
        using var client = off.CreateClient();
        var driver = new DriverCalls(client, await AuthTestData.SignInAsync(client, _mia));
        var entry = await AddEntryAsync(driver);
        var record = await AddRecordAsync(driver);

        Assert.False((await driver.ReadAsync<SignedInUserResponse>("/api/auth/me")).FilesEnabled);
        foreach (var path in new[] { EntryFiles(entry), RecordFiles(record) })
        {
            using var add = await driver.SendAsync(HttpMethod.Post, path, FileTestData.Form(FileTestData.Jpeg));
            await DriverCalls.AssertProblemTypeAsync(add, HttpStatusCode.NotFound, _disabled);
        }

        using var open = await driver.SendAsync(HttpMethod.Get, $"/api/files/{Guid.NewGuid()}");
        await DriverCalls.AssertProblemTypeAsync(open, HttpStatusCode.NotFound, _disabled);
        using var remove = await driver.SendAsync(HttpMethod.Post, $"/api/files/{Guid.NewGuid()}/remove");
        await DriverCalls.AssertProblemTypeAsync(remove, HttpStatusCode.NotFound, _disabled);

        var me = await _driver.ReadAsync<SignedInUserResponse>("/api/auth/me");
        Assert.Equal((true, 1), (me.FilesEnabled, me.MaxFileSizeMb));
    }

    [Fact]
    public async Task WhatIsNotASmallEnoughPictureIs400AndLeavesNothing()
    {
        var path = EntryFiles(await AddEntryAsync(_driver));
        byte[] pdf = [.. "%PDF-1.7"u8, 1, 2, 3];
        byte[] program = [0x4D, 0x5A, 0x90, 0, 3, 0, 0, 0];

        foreach (var (content, name, type) in new[]
        {
            (pdf, "receipt.pdf", "application/pdf"),
            (pdf, "receipt.jpg", "image/jpeg"),
            (program, "receipt.jpg", "image/jpeg"),
            (FileTestData.JpegOf((1024 * 1024) + 1), "large.jpg", "image/jpeg"),
            ([], "empty.jpg", "image/jpeg"),
        })
        {
            using var response = await _driver.SendAsync(HttpMethod.Post, path, FileTestData.Form(content, name, type));
            await DriverCalls.AssertFieldErrorAsync(response, "file");
        }

        using var form = new MultipartFormDataContent { { new StringContent("x"), "other" } };
        using var none = await _driver.SendAsync(HttpMethod.Post, path, form);
        await DriverCalls.AssertFieldErrorAsync(none, "file");

        Assert.Empty(_files.Kept);
        await AddAsync(_driver, path, FileTestData.JpegOf(1024 * 1024)); // Exactly the limit.
    }

    [Fact]
    public async Task ASixthPictureIsRefusedAndOneRemovedMakesRoom()
    {
        var path = EntryFiles(await AddEntryAsync(_driver));
        var first = await AddAsync(_driver, path, FileTestData.Jpeg);
        for (var i = 1; i < Attachment.MaxPerOwner - 1; i++)
        {
            await AddAsync(_driver, path, FileTestData.Jpeg);
        }

        // Two at once for the last place: both wait for the vehicle, and one is refused.
        var statuses = await DriverCalls.WhileLockedAsync(
            postgres.ConnectionString, "vehicle", _vehicle, "vehicle",
            () => StatusAsync(_driver, path), () => StatusAsync(_admin, path));
        Assert.Equal([HttpStatusCode.Created, HttpStatusCode.BadRequest], statuses.Order());
        Assert.Equal(Attachment.MaxPerOwner, _files.Kept.Count);

        await RemoveAsync(_driver, first);
        await AddAsync(_driver, path, FileTestData.Jpeg);
    }

    [Fact]
    public async Task AnEntrysPicturesFollowTheEntry()
    {
        // The admin's own entry: the driver sees neither it nor its files, and cannot add one.
        var ofAdmin = await AddEntryAsync(_admin);
        var hidden = await AddAsync(_admin, EntryFiles(ofAdmin), FileTestData.Jpeg);
        Assert.Equal(HttpStatusCode.NotFound, await OpenAsync(_driver, hidden));
        Assert.Equal(HttpStatusCode.NotFound, await RemoveAsync(_driver, hidden));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(_driver, EntryFiles(ofAdmin)));

        // Her own, while she may change it: after 7 days she opens it, and changes nothing.
        var own = await AddEntryAsync(_driver);
        var file = await AddAsync(_driver, EntryFiles(own), FileTestData.Jpeg);
        await ExecuteAsync("UPDATE log_entry SET created_at = created_at - interval '8 days' WHERE id = @id", own);
        Assert.Equal(HttpStatusCode.OK, await OpenAsync(_driver, file));
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(_driver, EntryFiles(own)));
        Assert.Equal(HttpStatusCode.Forbidden, await RemoveAsync(_driver, file));

        // With the entry removed, its files are gone for everyone.
        var entry = await EntryAsync(_admin, own);
        Assert.Equal(HttpStatusCode.NoContent, await _admin.StatusAsync(HttpMethod.Post, $"/api/log-entries/{own}/remove", new { entry.RowVersion }));
        Assert.Equal(HttpStatusCode.NotFound, await OpenAsync(_admin, file));
    }

    [Fact]
    public async Task ARecordsPicturesAreSeenByWhoSeesTheVehicleAndChangedByWhoAddsRecords()
    {
        var record = await AddRecordAsync(_admin);
        var file = await AddAsync(_admin, RecordFiles(record), FileTestData.Jpeg);
        var user = new DriverCalls(_client, await AuthTestData.SignInAsync(_client, _data.OrgUserA)); // Sees every vehicle; none is assigned to them.

        Assert.Equal(HttpStatusCode.OK, await OpenAsync(_driver, file));
        Assert.Equal(HttpStatusCode.OK, await OpenAsync(user, file));
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(user, RecordFiles(record)));
        Assert.Equal(HttpStatusCode.Forbidden, await RemoveAsync(user, file));
        await AddAsync(_driver, RecordFiles(record), FileTestData.Png);

        // The vehicle handed back, the driver sees none of it.
        await _admin.EndAsync(_assigned.Id);
        Assert.Equal(HttpStatusCode.NotFound, await OpenAsync(_driver, file));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(_driver, RecordFiles(record)));
        Assert.Equal(HttpStatusCode.NotFound, await RemoveAsync(_driver, file));
    }

    [Fact]
    public async Task ARecordsPicturesAreNotChangedWithoutTheRightToAddRecords()
    {
        var record = await AddRecordAsync(_admin);
        var file = await AddAsync(_admin, RecordFiles(record), FileTestData.Jpeg);
        await ExecuteAsync(
            """
            DELETE FROM organisation_role_permission g USING organisation_role r, permission p
            WHERE g.organisation_role_id = r.id AND g.permission_id = p.id
              AND r.tenant_id = @id AND r.code = 'driver' AND p.code = 'vehicle_record:write'
            """,
            _data.TenantA);

        // The vehicle is still assigned to her, so only the missing permission can refuse.
        var driver = new DriverCalls(_client, await AuthTestData.SignInAsync(_client, _mia));
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(driver, RecordFiles(record)));
        Assert.Equal(HttpStatusCode.Forbidden, await RemoveAsync(driver, file));
        Assert.Equal(HttpStatusCode.OK, await OpenAsync(driver, file));
        Assert.Equal([file], (await RecordAsync(driver, record)).Files);
    }

    [Fact]
    public async Task AFolderThatCannotBeWrittenToStopsTheApi()
    {
        var notAFolder = Path.Combine(_files.Root, "file");
        await File.WriteAllTextAsync(notAFolder, "x");
        await using var factory = new ApiFactory(postgres.ConnectionString, settings: new Dictionary<string, string> { ["Files:Path"] = notAFolder });

        var error = Assert.Throws<OptionsValidationException>(() => factory.Services);
        Assert.Contains("Files__Path", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFileMissingOnDiskIs404AndLogged()
    {
        var file = await AddAsync(_driver, EntryFiles(await AddEntryAsync(_driver)), FileTestData.Jpeg);
        File.Delete(Path.Combine(_files.Root, _data.TenantA.ToString(), file.Id.ToString()));

        Assert.Equal(HttpStatusCode.NotFound, await OpenAsync(_driver, file));
        Assert.Contains(_logs.Entries, e => e.Level == LogLevel.Error && e.Message.Contains(file.Id.ToString(), StringComparison.Ordinal));
    }

    [Fact]
    public async Task WhenTheRowCannotBeSavedTheFileIsDeletedAgain()
    {
        var path = EntryFiles(await AddEntryAsync(_driver));
        await ExecuteAsync("ALTER TABLE attachment ADD CONSTRAINT ck_test CHECK (false) NOT VALID", Guid.Empty);
        try
        {
            Assert.Equal(HttpStatusCode.InternalServerError, await StatusAsync(_driver, path));
            Assert.Empty(_files.Kept);
        }
        finally
        {
            await ExecuteAsync("ALTER TABLE attachment DROP CONSTRAINT ck_test", Guid.Empty);
        }
    }

    [Fact]
    public async Task TheSuperAdminsLimitCountsAtOnceAndOnlyInThatOrganisation()
    {
        const string Organisations = "/api/platform/organisations";
        var twoMb = FileTestData.JpegOf(2 * 1024 * 1024);
        var super = new DriverCalls(_client, await AuthTestData.SignInAsync(_client, _data.SuperAdmin));
        var adminB = new DriverCalls(_client, await AuthTestData.SignInAsync(_client, _data.OrgAdminB));
        var vehicleB = await VehicleTestData.AddVehicleAsync(_factory, _data.TenantB, "FILE2");
        var pathA = EntryFiles(await AddEntryAsync(_admin));
        var pathB = EntryFiles(await AddEntryAsync(adminB, vehicleB));
        Assert.Equal(HttpStatusCode.BadRequest, await StatusAsync(_admin, pathA, twoMb));

        var read = await super.ReadAsync<OrganisationResponse>($"{Organisations}/{_data.TenantA}");
        Assert.Equal(1, read.MaxFileSizeMb);
        Dictionary<string, object?> Body(object? limit, uint rowVersion) => new()
        {
            ["tradingName"] = read.TradingName,
            ["legalName"] = "A Limited",
            ["jurisdictionCode"] = "NZ",
            ["timeZone"] = "Pacific/Auckland",
            ["currency"] = "NZD",
            ["primaryContact"] = new { name = "Pat", email = "pat@example.com" },
            ["billingEmail"] = "accounts@example.com",
            ["physicalAddress"] = new { line1 = "1 Main Road", city = "Auckland", postcode = "1010", country = "NZ" },
            ["maxFileSizeMb"] = limit,
            ["rowVersion"] = rowVersion,
        };
        foreach (var wrong in new object[] { 0, 11, 1.5 })
        {
            using var refused = await super.SendAsync(HttpMethod.Put, $"{Organisations}/{_data.TenantA}", Body(wrong, read.RowVersion));
            await DriverCalls.AssertFieldErrorAsync(refused, "maxFileSizeMb");
        }

        Assert.Equal(HttpStatusCode.Forbidden, await _admin.StatusAsync(HttpMethod.Put, $"{Organisations}/{_data.TenantA}", Body(3, read.RowVersion)));
        var changed = await super.ReadAsync<OrganisationResponse>($"{Organisations}/{_data.TenantA}", HttpMethod.Put, Body(3, read.RowVersion));
        Assert.Equal(3, changed.MaxFileSizeMb);

        await AddAsync(_admin, pathA, twoMb);
        Assert.Equal(3, (await _admin.ReadAsync<SignedInUserResponse>("/api/auth/me")).MaxFileSizeMb);
        Assert.Equal(HttpStatusCode.BadRequest, await StatusAsync(adminB, pathB, twoMb));

        // Left out, as by a page from before the setting, it stays.
        Assert.Equal(3, (await super.ReadAsync<OrganisationResponse>($"{Organisations}/{_data.TenantA}", HttpMethod.Put, Body(null, changed.RowVersion))).MaxFileSizeMb);
    }

    private static string EntryFiles(Guid id) => $"/api/log-entries/{id}/files";

    private static string RecordFiles(Guid id) => $"/api/compliance-records/{id}/files";

    private async Task<Guid> AddEntryAsync(DriverCalls calls, Guid? vehicleId = null) =>
        (await calls.ReadAsync<LogEntryResponse>(
            "/api/log-entries", HttpMethod.Post, new { vehicleId = vehicleId ?? _vehicle, type = "tolls", date = DriverCalls.Today(_factory), amount = 5 })).Id;

    private async Task<Guid> AddRecordAsync(DriverCalls calls) =>
        (await calls.ReadAsync<VehicleResponse>(
            $"/api/vehicles/{_vehicle}/records", HttpMethod.Post,
            new { obligationCode = "wof", issuedOn = DriverCalls.Today(_factory), expiryDate = "2099-01-01" })).Records[0].Id;

    private static async Task<LogEntryResponse> EntryAsync(DriverCalls calls, Guid id) =>
        (await calls.ReadAsync<LogEntryListResponse>("/api/log-entries")).Items.Single(e => e.Id == id);

    private async Task<ComplianceRecordResponse> RecordAsync(DriverCalls calls, Guid id) =>
        (await calls.ReadAsync<VehicleResponse>($"/api/vehicles/{_vehicle}")).Records.Single(r => r.Id == id);

    private static async Task<FileResponse> AddAsync(DriverCalls calls, string path, byte[] content, string name = "receipt.jpg") =>
        await calls.ReadAsync<FileResponse>(path, HttpMethod.Post, FileTestData.Form(content, name));

    private static Task<HttpStatusCode> StatusAsync(DriverCalls calls, string path, byte[]? content = null) =>
        calls.StatusAsync(HttpMethod.Post, path, FileTestData.Form(content ?? FileTestData.Jpeg));

    private static Task<HttpStatusCode> OpenAsync(DriverCalls calls, FileResponse file) => calls.StatusAsync(HttpMethod.Get, $"/api/files/{file.Id}");

    private static Task<HttpStatusCode> RemoveAsync(DriverCalls calls, FileResponse file) => calls.StatusAsync(HttpMethod.Post, $"/api/files/{file.Id}/remove");

    private async Task ExecuteAsync(string sql, Guid id)
    {
        await using var connection = new NpgsqlConnection(postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("id", id);
        await command.ExecuteNonQueryAsync();
    }

    private sealed record VehicleAssignment(Guid Id);
}
