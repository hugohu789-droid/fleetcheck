using System.Net;
using FleetCheck.Application.Authorization;
using FleetCheck.Application.Common;
using FleetCheck.Application.Files;
using FleetCheck.Application.Vehicles;
using FleetCheck.Domain.Attachments;
using FleetCheck.Integration.Tests.Auth;
using FleetCheck.Integration.Tests.Drivers;
using FleetCheck.Integration.Tests.Vehicles;
using Npgsql;

namespace FleetCheck.Integration.Tests.Files;

/// <summary>
/// specs/vehicles.md, "Vehicle photos", criteria 2 to 5 and the API's part of 1. Criterion 6 is in
/// <c>TenantIsolation/FileTenantTests</c>; what the pages do with photos is tested there (Vitest).
/// </summary>
public sealed class VehiclePhotoTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
{
    private static readonly byte[] _small = [.. FileTestData.Png, 42];

    private readonly FileTestData _files = new();
    private ApiFactory _factory = null!; // Set in InitializeAsync, which xUnit runs before each test.
    private HttpClient _client = null!; // As above.
    private AuthTestData _data = null!; // As above.
    private DriverCalls _admin = null!; // As above: the Org Admin of A.
    private Guid _vehicle;

    private string Photos => $"/api/vehicles/{_vehicle}/files";

    public async Task InitializeAsync()
    {
        _factory = new ApiFactory(postgres.ConnectionString, settings: _files.Settings);
        _client = _factory.CreateClient();
        _data = await AuthTestData.CreateAsync(_factory, postgres.ConnectionString);
        _admin = new DriverCalls(_client, await AuthTestData.SignInAsync(_client, _data.OrgAdminA));
        _vehicle = await VehicleTestData.AddVehicleAsync(_factory, _data.TenantA, "PHOTO1");
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        _files.Dispose();
    }

    [Fact]
    public async Task ThePhotosAreOnTheVehicleLargeAndSmallAlsoAfterARestartAndTheOldestIsTheMainOne()
    {
        Assert.Null((await SummaryAsync(_admin)).MainPhotoId);
        Assert.Empty((await VehicleAsync(_admin)).Photos);

        var first = await AddAsync();
        var second = await AddAsync();

        Assert.Equal(("truck.jpg", "image/jpeg", FileTestData.Jpeg.Length), (first.FileName, first.ContentType, first.Size));
        Assert.Equal([first, second], (await VehicleAsync(_admin)).Photos);
        Assert.Equal(first.Id, (await SummaryAsync(_admin)).MainPhotoId);

        await using (var restarted = new ApiFactory(postgres.ConnectionString, settings: _files.Settings))
        {
            using var client = restarted.CreateClient();
            var admin = new DriverCalls(client, await AuthTestData.SignInAsync(client, _data.OrgAdminA));
            foreach (var (query, content, type) in new[] { ("", FileTestData.Jpeg, "image/jpeg"), ("?size=small", _small, "image/png") })
            {
                using var opened = await admin.SendAsync(HttpMethod.Get, $"/api/files/{first.Id}{query}");
                Assert.Equal(HttpStatusCode.OK, opened.StatusCode);
                Assert.Equal(content, await opened.Content.ReadAsByteArrayAsync());
                Assert.Equal(type, opened.Content.Headers.ContentType?.MediaType);
            }
        }

        // Removed, the next one is the main one, and neither size of the first is opened again.
        Assert.Equal(HttpStatusCode.NoContent, await RemoveAsync(_admin, first));
        Assert.Equal(HttpStatusCode.NotFound, await OpenAsync(_admin, first));
        Assert.Equal(HttpStatusCode.NotFound, await OpenAsync(_admin, first, "?size=small"));
        Assert.Equal([second], (await VehicleAsync(_admin)).Photos);
        Assert.Equal(second.Id, (await SummaryAsync(_admin)).MainPhotoId);
    }

    [Fact]
    public async Task WithFilesOffAVehicleHasNoPhotosAndTheEndpointIs404()
    {
        await AddAsync(); // From a time when files were on.
        await using var off = new ApiFactory(postgres.ConnectionString);
        using var client = off.CreateClient();
        var admin = new DriverCalls(client, await AuthTestData.SignInAsync(client, _data.OrgAdminA));

        using var add = await admin.SendAsync(HttpMethod.Post, Photos, FileTestData.PhotoForm(FileTestData.Jpeg, _small));

        await DriverCalls.AssertProblemTypeAsync(add, HttpStatusCode.NotFound, "urn:fleetcheck:problem:files-disabled");
        Assert.Empty((await VehicleAsync(admin)).Photos);
        Assert.Null((await SummaryAsync(admin)).MainPhotoId);
    }

    [Fact]
    public async Task AWrongPhotoOrSmallPictureIs400OnItsFieldAndLeavesNothing()
    {
        byte[] pdf = [.. "%PDF-1.7"u8, 1, 2, 3];
        byte[] program = [0x4D, 0x5A, 0x90, 0, 3, 0, 0, 0];
        foreach (var (content, small, field) in new (byte[], byte[]?, string)[]
        {
            (pdf, _small, "file"),
            (program, _small, "file"),
            (FileTestData.JpegOf((1024 * 1024) + 1), _small, "file"),
            (FileTestData.Jpeg, null, "thumbnail"),
            (FileTestData.Jpeg, program, "thumbnail"),
            (FileTestData.Jpeg, [], "thumbnail"),
            (FileTestData.Jpeg, FileTestData.JpegOf(Attachment.ThumbnailMaxSize + 1), "thumbnail"),
        })
        {
            using var response = await _admin.SendAsync(HttpMethod.Post, Photos, FileTestData.PhotoForm(content, small));
            await DriverCalls.AssertFieldErrorAsync(response, field);
        }

        Assert.Empty(_files.Kept);
        Assert.Empty((await VehicleAsync(_admin)).Photos);

        // Exactly the two limits.
        Assert.Equal(HttpStatusCode.Created, await StatusAsync(_admin, FileTestData.JpegOf(1024 * 1024), FileTestData.JpegOf(Attachment.ThumbnailMaxSize)));
    }

    [Fact]
    public async Task WhenTheRowCannotBeSavedBothFilesAreDeletedAgain()
    {
        await ExecuteAsync("ALTER TABLE attachment ADD CONSTRAINT ck_test CHECK (false) NOT VALID");
        try
        {
            Assert.Equal(HttpStatusCode.InternalServerError, await StatusAsync(_admin));
            Assert.Empty(_files.Kept);
        }
        finally
        {
            await ExecuteAsync("ALTER TABLE attachment DROP CONSTRAINT ck_test");
        }
    }

    [Fact]
    public async Task ASixthPhotoIsRefusedAlsoOfTwoAtOnceAndARecordsPicturesDoNotCount()
    {
        var record = (await _admin.ReadAsync<VehicleResponse>(
            $"/api/vehicles/{_vehicle}/records", HttpMethod.Post,
            new { obligationCode = "wof", issuedOn = DriverCalls.Today(_factory), expiryDate = "2099-01-01" })).Records.Single();
        await _admin.ReadAsync<FileResponse>($"/api/compliance-records/{record.Id}/files", HttpMethod.Post, FileTestData.Form(FileTestData.Jpeg));
        for (var i = 1; i < Attachment.MaxPerOwner; i++)
        {
            await AddAsync();
        }

        var statuses = await DriverCalls.WhileLockedAsync(
            postgres.ConnectionString, "vehicle", _vehicle, "vehicle", () => StatusAsync(_admin), () => StatusAsync(_admin));

        Assert.Equal([HttpStatusCode.Created, HttpStatusCode.BadRequest], statuses.Order());
        Assert.Equal((2 * Attachment.MaxPerOwner) + 1, _files.Kept.Count); // Each with its small one, and the record's.
    }

    [Fact]
    public async Task AnArchivedVehicleKeepsItsPhotosAndGetsNoNewOne()
    {
        var photo = await AddAsync();
        await ExecuteAsync("UPDATE vehicle SET operational_status = 'Archived' WHERE id = @id");

        using var response = await _admin.SendAsync(HttpMethod.Post, Photos, FileTestData.PhotoForm(FileTestData.Jpeg, _small));

        await DriverCalls.AssertFieldErrorAsync(response, "file");
        Assert.Equal([photo], (await VehicleAsync(_admin)).Photos);
        Assert.Equal(HttpStatusCode.OK, await OpenAsync(_admin, photo));
    }

    [Fact]
    public async Task WhoSeesTheVehicleSeesItsPhotosAndWhoEditsVehiclesChangesThem()
    {
        var photo = await AddAsync();
        var other = await VehicleTestData.AddVehicleAsync(_factory, _data.TenantA, "PHOTO2");
        var ofOther = await _admin.ReadAsync<FileResponse>($"/api/vehicles/{other}/files", HttpMethod.Post, FileTestData.PhotoForm(FileTestData.Jpeg, _small));
        var mia = await AuthTestData.AddNamedAppUserAsync(_factory, _data.TenantA, "Mia Tane", SystemRoles.Driver);
        var miaDriver = await _admin.LinkAsync(await _admin.AddAsync("Mia"), mia.Id);
        await _admin.AssignAsync(_vehicle, miaDriver.Id);
        var driver = new DriverCalls(_client, await AuthTestData.SignInAsync(_client, mia));
        var user = new DriverCalls(_client, await AuthTestData.SignInAsync(_client, _data.OrgUserA));
        var manager = new DriverCalls(_client, await AuthTestData.SignInAsync(
            _client, await AuthTestData.AddNamedAppUserAsync(_factory, _data.TenantA, "Finn Manager", SystemRoles.FleetManager)));

        foreach (var caller in new[] { driver, user })
        {
            Assert.Equal(HttpStatusCode.OK, await OpenAsync(caller, photo));
            Assert.Equal(HttpStatusCode.OK, await OpenAsync(caller, photo, "?size=small"));
            Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(caller));
            Assert.Equal(HttpStatusCode.Forbidden, await RemoveAsync(caller, photo));
        }

        Assert.Equal(HttpStatusCode.NotFound, await OpenAsync(driver, ofOther));
        Assert.Equal(HttpStatusCode.NotFound, await OpenAsync(driver, ofOther, "?size=small"));
        Assert.Equal(HttpStatusCode.NotFound, await RemoveAsync(driver, ofOther));

        Assert.Equal(HttpStatusCode.Created, await StatusAsync(manager));
        Assert.Equal(HttpStatusCode.NoContent, await RemoveAsync(manager, photo));
    }

    [Fact]
    public async Task AnotherSizeIs400AndAFileWithoutASmallOneIsSentAsItIs()
    {
        var photo = await AddAsync();
        using var wrong = await _admin.SendAsync(HttpMethod.Get, $"/api/files/{photo.Id}?size=huge");
        await DriverCalls.AssertFieldErrorAsync(wrong, "size");

        var record = (await _admin.ReadAsync<VehicleResponse>(
            $"/api/vehicles/{_vehicle}/records", HttpMethod.Post,
            new { obligationCode = "wof", issuedOn = DriverCalls.Today(_factory), expiryDate = "2099-01-01" })).Records.Single();
        var ofRecord = await _admin.ReadAsync<FileResponse>($"/api/compliance-records/{record.Id}/files", HttpMethod.Post, FileTestData.Form(FileTestData.Jpeg));
        using var opened = await _admin.SendAsync(HttpMethod.Get, $"/api/files/{ofRecord.Id}?size=small");
        Assert.Equal(FileTestData.Jpeg, await opened.Content.ReadAsByteArrayAsync());
    }

    private Task<FileResponse> AddAsync() => _admin.ReadAsync<FileResponse>(Photos, HttpMethod.Post, FileTestData.PhotoForm(FileTestData.Jpeg, _small));

    private Task<HttpStatusCode> StatusAsync(DriverCalls calls, byte[]? content = null, byte[]? small = null) =>
        calls.StatusAsync(HttpMethod.Post, Photos, FileTestData.PhotoForm(content ?? FileTestData.Jpeg, small ?? _small));

    private static Task<HttpStatusCode> OpenAsync(DriverCalls calls, FileResponse file, string query = "") =>
        calls.StatusAsync(HttpMethod.Get, $"/api/files/{file.Id}{query}");

    private static Task<HttpStatusCode> RemoveAsync(DriverCalls calls, FileResponse file) => calls.StatusAsync(HttpMethod.Post, $"/api/files/{file.Id}/remove");

    private Task<VehicleResponse> VehicleAsync(DriverCalls calls) => calls.ReadAsync<VehicleResponse>($"/api/vehicles/{_vehicle}");

    private async Task<VehicleSummaryResponse> SummaryAsync(DriverCalls calls) =>
        (await calls.ReadAsync<PagedResponse<VehicleSummaryResponse>>("/api/vehicles?pageSize=100")).Items.Single(v => v.Id == _vehicle);

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("id", _vehicle);
        await command.ExecuteNonQueryAsync();
    }
}
