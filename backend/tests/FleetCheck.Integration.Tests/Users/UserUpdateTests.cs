using System.Data.Common;
using System.Net;
using FleetCheck.Application.Authorization;
using FleetCheck.Infrastructure.Persistence;
using FleetCheck.Integration.Tests.Auth;
using FleetCheck.Integration.Tests.Logs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static FleetCheck.Integration.Tests.Auth.ChangePasswordCalls;

namespace FleetCheck.Integration.Tests.Users;

/// <summary>
/// SPEC FR-U1 and FR-U2, renaming a user: the Org Admin renames a user of their own organisation with the row
/// version they read (docs/backend.md: a stale version is 409), the change is audited (FR-L1), and no other role
/// may do it. Each test has its own organisations (<see cref="AuthTestData"/>).
/// </summary>
public sealed class UserUpdateTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
{
    private readonly RaceBeforeUpdate _race = new(postgres.ConnectionString);
    private ApiFactory _factory = null!; // Set in InitializeAsync, which xUnit runs before each test.
    private HttpClient _client = null!; // As above.
    private AuthTestData _data = null!; // As above.

    public async Task InitializeAsync()
    {
        _factory = new ApiFactory(postgres.ConnectionString, services =>
            services.ConfigureDbContext<FleetCheckDbContext>(options => options.AddInterceptors(_race)));
        _client = _factory.CreateClient();
        _data = await AuthTestData.CreateAsync(_factory, postgres.ConnectionString);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task TheOrgAdminRenamesAUserWithTheVersionTheyRead()
    {
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        var read = await UserCalls.GetOneAsync(_client, token, _data.OrgUserA.Id);

        using var response = await UserCalls.PutAsync(_client, token, _data.OrgUserA.Id, new { displayName = "  Renamed User  ", rowVersion = read.RowVersion });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var renamed = await UserCalls.ReadUserAsync(response);
        Assert.Equal(("Renamed User", read.Email), (renamed.DisplayName, renamed.Email));
        Assert.NotEqual(read.RowVersion, renamed.RowVersion);
        var after = await UserCalls.GetOneAsync(_client, token, _data.OrgUserA.Id);
        Assert.Equal(("Renamed User", renamed.RowVersion), (after.DisplayName, after.RowVersion));
    }

    [Fact]
    public async Task ARenameIsAuditedWithTheOldAndNewNameAndTheOrgAdminAsTheActor()
    {
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        var read = await UserCalls.GetOneAsync(_client, token, _data.OrgUserA.Id);

        using var response = await UserCalls.PutAsync(_client, token, _data.OrgUserA.Id, new { displayName = "Audited Name", rowVersion = read.RowVersion });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var row = Assert.Single(await AuditRows.OfEntityAsync(postgres.ConnectionString, _data.OrgUserA.Id), r => r.Action == "Updated");
        Assert.Equal(("audit_log", _data.TenantA, "app_user"), (row.Table, row.TenantId, row.EntityType));
        Assert.Equal((_data.OrgAdminA.Id, "AppUser"), (row.ActedBy, row.ActedByKind));
        var field = Assert.Single(row.Fields);
        Assert.Equal(("display_name", read.DisplayName, "Audited Name", false), (field.Field, field.OldValue, field.NewValue, field.ValuesHidden));
    }

    [Theory]
    [InlineData("Renamed Again")]
    [InlineData(null)] // The name unchanged: still 409, not a 200 for a stale copy.
    public async Task AStaleVersionIsAConflictAndChangesNothing(string? secondName)
    {
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        var stale = await UserCalls.GetOneAsync(_client, token, _data.OrgUserA.Id);
        using (var first = await UserCalls.PutAsync(_client, token, _data.OrgUserA.Id, new { displayName = "First Rename", rowVersion = stale.RowVersion }))
        {
            Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        }

        var before = await StoredAsync(_data.OrgUserA.Id);
        var audited = (await AuditRows.OfEntityAsync(postgres.ConnectionString, _data.OrgUserA.Id)).Count;

        using var second = await UserCalls.PutAsync(_client, token, _data.OrgUserA.Id, new { displayName = secondName ?? "First Rename", rowVersion = stale.RowVersion });

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal("application/problem+json", second.Content.Headers.ContentType?.MediaType);
        Assert.Equal(before, await StoredAsync(_data.OrgUserA.Id));
        Assert.Equal(audited, (await AuditRows.OfEntityAsync(postgres.ConnectionString, _data.OrgUserA.Id)).Count);
    }

    [Fact]
    public async Task AWriteBetweenTheLoadAndTheSaveIsAConflictNotAnError()
    {
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        var read = await UserCalls.GetOneAsync(_client, token, _data.OrgUserA.Id);
        var audited = (await AuditRows.OfEntityAsync(postgres.ConnectionString, _data.OrgUserA.Id)).Count;
        _race.UserId = _data.OrgUserA.Id;

        using var response = await UserCalls.PutAsync(_client, token, _data.OrgUserA.Id, new { displayName = "Loses The Race", rowVersion = read.RowVersion });

        Assert.True(_race.Raced, "The other write did not run before the rename's UPDATE.");
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(RaceBeforeUpdate.OtherName, (await StoredAsync(_data.OrgUserA.Id)).DisplayName);
        Assert.Equal(audited, (await AuditRows.OfEntityAsync(postgres.ConnectionString, _data.OrgUserA.Id)).Count);
    }

    [Fact]
    public async Task ARenameWithTheVersionFromBeforeAPasswordChangeIsAConflict()
    {
        var adminToken = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        var read = await UserCalls.GetOneAsync(_client, adminToken, _data.OrgUserA.Id);
        var userToken = await AuthTestData.SignInAsync(_client, _data.OrgUserA);
        Assert.Equal(HttpStatusCode.NoContent, (await ChangeAsync(_client, userToken, Body())).Status);
        var before = await StoredAsync(_data.OrgUserA.Id);

        using var response = await UserCalls.PutAsync(_client, adminToken, _data.OrgUserA.Id, new { displayName = "After The Change", rowVersion = read.RowVersion });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(before, await StoredAsync(_data.OrgUserA.Id));
    }

    [Theory]
    [InlineData(null, "displayName")]
    [InlineData("", "displayName")]
    [InlineData("   ", "displayName")]
    [InlineData("201", "displayName")]
    [InlineData("no-version", "rowVersion")]
    public async Task AnInvalidRequestIsRefusedWithTheFieldNamed(string? name, string field)
    {
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        var read = await UserCalls.GetOneAsync(_client, token, _data.OrgUserA.Id);
        var before = await StoredAsync(_data.OrgUserA.Id);
        object body = name switch
        {
            "201" => new { displayName = new string('x', 201), rowVersion = read.RowVersion },
            "no-version" => new { displayName = "Has No Version" },
            _ => new { displayName = name, rowVersion = read.RowVersion },
        };

        using var response = await UserCalls.PutAsync(_client, token, _data.OrgUserA.Id, body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await UserCalls.ReadJsonAsync(response)).GetProperty("errors");
        Assert.Equal([field], errors.EnumerateObject().Select(e => e.Name));
        Assert.Equal(before, await StoredAsync(_data.OrgUserA.Id));
    }

    // PostgreSQL's text refuses NUL, so a name with one reached the save and answered 500 (#67 design round 1).
    // Control characters are refused as a bad name instead, by the validator. An unpaired surrogate has no UTF-8
    // form either; the JSON reader already refuses its escape, and UserFields.DisplayName refuses one that arrives
    // another way (Domain.Tests). Either way the key is the published field, displayName (SPEC 7). Each case is a
    // name with these code units in the middle (or at the end), sent as JSON escapes.
    [Theory]
    [InlineData("Bad", new[] { 0x0000 }, "Name", "displayName")]
    [InlineData("Bad Name", new[] { 0x0000 }, "", "displayName")]
    [InlineData("Bad", new[] { 0x0009 }, "Name", "displayName")]
    [InlineData("Bad", new[] { 0x007F }, "Name", "displayName")]
    [InlineData("Bad", new[] { 0x0085 }, "Name", "displayName")]
    [InlineData("Bad", new[] { 0xD800 }, "Name", "displayName")]
    [InlineData("Bad Name", new[] { 0xD83D }, "", "displayName")]
    [InlineData("Bad", new[] { 0xDC00 }, "Name", "displayName")]
    [InlineData("Bad", new[] { 0xDE00, 0xD83D }, "Name", "displayName")]
    public async Task ANameWithAControlCharacterOrAnUnpairedSurrogateIsRefusedWithTheFieldNamed(string before, int[] codeUnits, string after, string field)
    {
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        var read = await UserCalls.GetOneAsync(_client, token, _data.OrgUserA.Id);
        var stored = await StoredAsync(_data.OrgUserA.Id);
        var name = before + string.Concat(codeUnits.Select(UserCalls.JsonEscape)) + after;

        using var response = await UserCalls.PutJsonAsync(_client, token, _data.OrgUserA.Id,
            $$"""{"displayName":"{{name}}","rowVersion":{{read.RowVersion}}}""");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await UserCalls.ReadJsonAsync(response)).GetProperty("errors");
        Assert.Equal([field], errors.EnumerateObject().Select(e => e.Name));
        Assert.Equal(stored, await StoredAsync(_data.OrgUserA.Id));
    }

    [Fact]
    public async Task ANameWithASurrogatePairIsAccepted()
    {
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        var read = await UserCalls.GetOneAsync(_client, token, _data.OrgUserA.Id);

        // U+1F600 as the escaped pair a client sends: one whole character outside the BMP, which is stored.
        var pair = UserCalls.JsonEscape(0xD83D) + UserCalls.JsonEscape(0xDE00);
        using var response = await UserCalls.PutJsonAsync(_client, token, _data.OrgUserA.Id,
            $$"""{"displayName":"Pat {{pair}}","rowVersion":{{read.RowVersion}}}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Pat " + char.ConvertFromUtf32(0x1F600), (await UserCalls.GetOneAsync(_client, token, _data.OrgUserA.Id)).DisplayName);
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("\"abc\"")]
    [InlineData("4294967296")] // One more than a row version can be.
    [InlineData("1.5")]
    public async Task AVersionThatIsNotARowVersionIsRefusedWithTheFieldNamed(string rowVersion)
    {
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        var before = await StoredAsync(_data.OrgUserA.Id);

        using var response = await UserCalls.PutJsonAsync(_client, token, _data.OrgUserA.Id, $$"""{"displayName":"Renamed","rowVersion":{{rowVersion}}}""");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await UserCalls.ReadJsonAsync(response)).GetProperty("errors");
        Assert.Equal(["rowVersion"], errors.EnumerateObject().Select(e => e.Name));
        Assert.Equal(before, await StoredAsync(_data.OrgUserA.Id));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")] // Trimmed away.
    public async Task TheSameNameWithTheCurrentVersionWritesNothing(string around)
    {
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        var read = await UserCalls.GetOneAsync(_client, token, _data.OrgUserA.Id);
        var audited = (await AuditRows.OfEntityAsync(postgres.ConnectionString, _data.OrgUserA.Id)).Count;

        using var response = await UserCalls.PutAsync(_client, token, _data.OrgUserA.Id, new { displayName = around + read.DisplayName + around, rowVersion = read.RowVersion });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(read.RowVersion, (await UserCalls.ReadUserAsync(response)).RowVersion);
        Assert.Equal(audited, (await AuditRows.OfEntityAsync(postgres.ConnectionString, _data.OrgUserA.Id)).Count);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")] // The limit counts the name without the spaces around it.
    public async Task ANameOfExactlyTwoHundredCharactersIsAccepted(string around)
    {
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        var read = await UserCalls.GetOneAsync(_client, token, _data.OrgUserA.Id);
        var name = new string('y', 200);

        using var response = await UserCalls.PutAsync(_client, token, _data.OrgUserA.Id, new { displayName = around + name + around, rowVersion = read.RowVersion });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(name, (await StoredAsync(_data.OrgUserA.Id)).DisplayName);
    }

    [Fact]
    public async Task AnUnknownIdIsNotFound()
    {
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);

        using var response = await UserCalls.PutAsync(_client, token, Guid.CreateVersion7(), new { displayName = "Nobody", rowVersion = 1u });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("OrgUser", HttpStatusCode.Forbidden)]
    [InlineData("SuperAdmin", HttpStatusCode.Forbidden)]
    [InlineData("NoToken", HttpStatusCode.Unauthorized)]
    public async Task NoRoleButTheOrgAdminMayRenameUsers(string who, HttpStatusCode expected)
    {
        var adminToken = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        var read = await UserCalls.GetOneAsync(_client, adminToken, _data.OrgAdminA.Id);
        var token = who switch
        {
            "OrgUser" => await AuthTestData.SignInAsync(_client, _data.OrgUserA),
            "SuperAdmin" => await AuthTestData.SignInAsync(_client, _data.SuperAdmin),
            _ => null,
        };
        var before = await StoredAsync(_data.OrgAdminA.Id);

        using var response = await UserCalls.PutAsync(_client, token, _data.OrgAdminA.Id, new { displayName = "Not Allowed", rowVersion = read.RowVersion });

        Assert.Equal(expected, response.StatusCode);
        Assert.Equal(before, await StoredAsync(_data.OrgAdminA.Id));
    }

    /// <summary>
    /// FR-A4 (since #68): only the Super Admin may rename a shared account (today <c>is_demo</c>). An Org Admin, shared
    /// (the public account) or not, gets 403, whatever version or name it sends: the refusal comes before the row
    /// version check, and the same name is refused too. Nothing is written. (That an email sent along is ignored is shown by
    /// <see cref="ASharedOrgAdminMayStillRenameANonSharedUser"/>, where the rename succeeds.)
    /// </summary>
    [Theory]
    [InlineData(false, "current")]
    [InlineData(false, "stale")]
    [InlineData(false, "same-name")]
    [InlineData(true, "current")]
    [InlineData(true, "stale")]
    [InlineData(true, "same-name")]
    public async Task AnOrgAdminCannotRenameASharedAccount(bool actorIsShared, string request)
    {
        var shared = await AuthTestData.AddDemoAppUserAsync(_factory, _data.TenantA);
        var actor = actorIsShared ? await AuthTestData.AddDemoAppUserAsync(_factory, _data.TenantA) : _data.OrgAdminA;
        var token = await AuthTestData.SignInAsync(_client, actor);

        await AssertRenameRefusedAsync(token, shared.Id, request);
    }

    [Fact]
    public async Task ASharedOrgAdminCannotRenameItself()
    {
        var shared = await AuthTestData.AddDemoAppUserAsync(_factory, _data.TenantA);
        var token = await AuthTestData.SignInAsync(_client, shared);

        await AssertRenameRefusedAsync(token, shared.Id, "current");
    }

    [Fact]
    public async Task ASharedOrgAdminMayStillRenameANonSharedUser()
    {
        // FR-A4: a shared Org Admin may edit the non-shared users of its own organisation.
        var shared = await AuthTestData.AddDemoAppUserAsync(_factory, _data.TenantA);
        var token = await AuthTestData.SignInAsync(_client, shared);
        var read = await UserCalls.GetOneAsync(_client, token, _data.OrgUserA.Id);

        // An email sent with a rename that succeeds is not stored: the request has no email (FR-A4, FR-U1).
        using var response = await UserCalls.PutAsync(_client, token, _data.OrgUserA.Id, new { displayName = "Renamed By Shared", rowVersion = read.RowVersion, email = "taken@example.com" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var renamed = await UserCalls.ReadUserAsync(response);
        Assert.Equal(("Renamed By Shared", read.Email), (renamed.DisplayName, renamed.Email));
        Assert.Equal(read.Email, (await UserCalls.GetOneAsync(_client, token, _data.OrgUserA.Id)).Email);
    }

    private async Task AssertRenameRefusedAsync(string token, Guid sharedId, string request)
    {
        var read = await UserCalls.GetOneAsync(_client, token, sharedId);
        Assert.True(read.IsShared, "The target is not a shared account.");
        var before = await StoredAsync(sharedId);
        var audited = (await AuditRows.OfEntityAsync(postgres.ConnectionString, sharedId)).Select(r => r.Id).ToList();
        var body = request switch
        {
            "stale" => new { displayName = "Shared Renamed", rowVersion = unchecked(read.RowVersion - 1), email = "taken@example.com" },
            "same-name" => new { displayName = read.DisplayName, rowVersion = read.RowVersion, email = "taken@example.com" },
            _ => new { displayName = "Shared Renamed", rowVersion = read.RowVersion, email = "taken@example.com" },
        };

        using var response = await UserCalls.PutAsync(_client, token, sharedId, body);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var problem = await UserCalls.ReadJsonAsync(response);
        Assert.Equal(403, problem.GetProperty("status").GetInt32());
        Assert.Equal(before, await StoredAsync(sharedId));
        Assert.Equal(read.Email, (await UserCalls.GetOneAsync(_client, token, sharedId)).Email);
        Assert.Equal(audited, (await AuditRows.OfEntityAsync(postgres.ConnectionString, sharedId)).Select(r => r.Id).ToList());
    }

    private async Task<(string DisplayName, uint RowVersion, DateTimeOffset UpdatedAt, Guid? UpdatedBy)> StoredAsync(Guid id)
    {
        await using var connection = new NpgsqlConnection(postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT display_name, xmin, updated_at, updated_by FROM app_user WHERE id = @id", connection);
        command.Parameters.AddWithValue("id", id);
        await using var reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync(), "No user with that ID.");
        return (reader.GetString(0), reader.GetFieldValue<uint>(1), reader.GetFieldValue<DateTimeOffset>(2), reader.IsDBNull(3) ? null : reader.GetGuid(3));
    }

    /// <summary>
    /// Once <see cref="UserId"/> is set, commits another change to that user's row on its own connection just before
    /// the next command that updates <c>app_user</c> runs: a write that lands between the rename's load and its save.
    /// </summary>
    private sealed class RaceBeforeUpdate(string connectionString) : DbCommandInterceptor
    {
        public const string OtherName = "Changed By Another Write";

        public Guid? UserId { get; set; }

        public bool Raced { get; private set; }

        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            if (UserId is { } id && !Raced && command.CommandText.Contains("UPDATE app_user", StringComparison.Ordinal))
            {
                Raced = true;
                await using var connection = new NpgsqlConnection(connectionString);
                await connection.OpenAsync(cancellationToken);
                await using var other = new NpgsqlCommand("UPDATE app_user SET display_name = @name WHERE id = @id", connection);
                other.Parameters.AddWithValue("name", OtherName);
                other.Parameters.AddWithValue("id", id);
                Assert.Equal(1, await other.ExecuteNonQueryAsync(cancellationToken));
            }

            return result;
        }
    }
}
