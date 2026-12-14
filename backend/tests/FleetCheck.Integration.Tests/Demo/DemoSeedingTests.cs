using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FleetCheck.Application.Auth;
using FleetCheck.Application.Authorization;
using FleetCheck.Application.Demo;
using FleetCheck.Infrastructure.Persistence;
using FleetCheck.Integration.Tests.Files;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace FleetCheck.Integration.Tests.Demo;

/// <summary>
/// Demo organisations and accounts (FR-A4): with demo mode on, the API writes organisations A and B with an
/// Org Admin and an Org User each, and a Driver in A, all flagged is_demo, at start-up, and no platform user (the Super Admin is
/// FleetAdmin, from secrets); each signs in with the public demo password and has its role. A second start writes
/// nothing more, also on a database the old version seeded with its public Super Admin, and the seed is all or
/// nothing. GET /api/auth/demo-accounts lists the accounts in demo mode only. Each test runs on a
/// database of its own, migrated first, because the demo emails are fixed.
/// </summary>
public sealed class DemoSeedingTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private static readonly DemoAccount[] _organisationAccounts = [.. DemoAccounts.All];

    [Fact]
    public async Task DemoModeWritesTwoOrganisationsWithTheirAccountsAndNoPlatformUser()
    {
        var database = await NewDatabaseAsync();

        await using var _ = await StartAsync(database, demoEnabled: true);

        var users = await QueryAsync(database, "SELECT u.email, u.is_demo, t.name, u.tenant_id FROM app_user u JOIN tenant t ON t.id = u.tenant_id");
        Assert.Equal(_organisationAccounts.Select(a => a.Email).Order(), users.Select(u => (string)u[0]).Order());
        Assert.All(users, u => Assert.True((bool)u[1]));
        foreach (var user in users)
        {
            Assert.Equal(_organisationAccounts.Single(a => a.Email == (string)user[0]).Organisation, (string)user[2]);
        }

        // One organisation each for A and B, so A's users share a tenant and B's are in another.
        Assert.Equal(2, users.Select(u => (Guid)u[3]).Distinct().Count());
        Assert.Equal(new[] { DemoAccounts.OrganisationA, DemoAccounts.OrganisationB }.Order(), (await QueryAsync(database, "SELECT name FROM tenant ORDER BY name")).Select(r => (string)r[0]));

        // FR-A4: no platform user is seeded with a password.
        Assert.Equal(5, DemoAccounts.All.Count);
        Assert.Equal(0L, await CountAsync(database, "platform_user"));
    }

    [Fact]
    public async Task EveryDemoAccountSignsInWithThePublicPasswordAndHasItsRole()
    {
        var database = await NewDatabaseAsync();
        await using var factory = await StartAsync(database, demoEnabled: true);
        using var client = factory.CreateClient();

        foreach (var account in DemoAccounts.All)
        {
            using var login = await client.PostAsJsonAsync(new Uri("/api/auth/login", UriKind.Relative), new { email = account.Email, password = DemoAccounts.Password });
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
            var token = (await login.Content.ReadFromJsonAsync<AccessTokenResponse>())!.AccessToken;

            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/api/auth/me", UriKind.Relative));
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var me = await client.SendAsync(request);
            var user = (await me.Content.ReadFromJsonAsync<SignedInUserResponse>())!;
            Assert.Equal([account.RoleCode], user.Roles.Select(r => r.Code));
            Assert.Equal(SystemRoles.All.Single(r => r.Code == account.RoleCode).Permissions.Order(), user.Permissions.Order());
            Assert.Equal(account.Organisation, user.OrganisationName);
            Assert.True(user.IsDemo);
            Assert.False(user.IsPlatformUser);
        }
    }

    [Fact]
    public async Task TheDemoOrganisationsGetTheirDetailsOnceAndKeepTheSuperAdminsChanges()
    {
        // The organisation fields (FR-T1) came after the demo organisations: their details are filled in at start
        // while the legal name is empty, so the Super Admin's edit form has every required field.
        var database = await NewDatabaseAsync();
        await using (await StartAsync(database, demoEnabled: true))
        {
        }

        var rows = await QueryAsync(database, "SELECT name, legal_name, jurisdiction_code, billing_email, physical_line1, status, code FROM tenant ORDER BY name");
        Assert.Equal(2, rows.Count);
        Assert.All(rows, r =>
        {
            Assert.Equal($"{r[0]} Limited", r[1]);
            Assert.Equal(("NZ", "Active"), ((string)r[2], (string)r[5]));
            Assert.EndsWith($"@{DemoAccounts.Domain}", (string)r[3], StringComparison.Ordinal);
            Assert.NotNull(r[4]);
            Assert.Matches("^FC-\\d{4}$", (string)r[6]);
        });

        await ExecuteAsync(database, "UPDATE tenant SET legal_name = 'Changed by the Super Admin';");
        await using (await StartAsync(database, demoEnabled: true))
        {
        }

        var after = await QueryAsync(database, "SELECT DISTINCT legal_name FROM tenant");
        Assert.Equal("Changed by the Super Admin", (string)Assert.Single(after)[0]);
    }

    [Fact]
    public async Task ASecondStartWritesNothingMore()
    {
        var database = await NewDatabaseAsync();
        await using (await StartAsync(database, demoEnabled: true))
        {
        }

        // The second start finds the demo data and skips the seed; it does not try again and fail on the
        // unique email index, which would also leave the counts unchanged.
        var logs = new CapturingLoggerProvider();
        await using (await StartAsync(database, demoEnabled: true, logs))
        {
        }

        Assert.Contains("Demo data: already there", logs.Messages);
        Assert.DoesNotContain(logs.Entries, e => e.Level >= LogLevel.Warning && e.Category.Contains("Demo", StringComparison.Ordinal));
        Assert.Equal(2L, await CountAsync(database, "tenant"));
        Assert.Equal((long)DemoAccounts.All.Count, await CountAsync(database, "app_user"));
        Assert.Equal(0L, await CountAsync(database, "platform_user"));
    }

    [Fact]
    public async Task EachDemoOrganisationGetsAFewVehiclesOnceAlsoOnADatabaseSeededBeforeVehiclesExisted()
    {
        // specs/vehicles.md, Demo v1, part 1: a few vehicles per shared test organisation, so the pages show data.
        var database = await NewDatabaseAsync();
        await using (await StartAsync(database, demoEnabled: true))
        {
        }

        var perOrganisation = "SELECT t.name, count(*) FROM vehicle v JOIN tenant t ON t.id = v.tenant_id GROUP BY t.name ORDER BY t.name";
        var first = (await QueryAsync(database, perOrganisation)).Select(r => ((string)r[0], (long)r[1])).ToList();
        Assert.Equal([DemoAccounts.OrganisationB, DemoAccounts.OrganisationA], first.Select(r => r.Item1));
        Assert.All(first, r => Assert.InRange(r.Item2, 2L, 10L));
        Assert.True(await CountAsync(database, "compliance_record") > 0);
        Assert.True(await CountAsync(database, "odometer_reading") > 0);

        // Their due items are calculated at once (specs/compliance-engine.md, Demo v1), not at the daily job's next run.
        Assert.Equal(0L, (long)(await QueryAsync(database, "SELECT count(*) FROM vehicle v WHERE NOT EXISTS (SELECT 1 FROM due_item d WHERE d.vehicle_id = v.id)")).Single()[0]);

        // A second start adds nothing.
        await using (await StartAsync(database, demoEnabled: true))
        {
        }

        Assert.Equal(first, (await QueryAsync(database, perOrganisation)).Select(r => ((string)r[0], (long)r[1])));

        // The live site's database was seeded before vehicles existed: its organisations get them at the next start.
        await ExecuteAsync(database, "DELETE FROM vehicle_assignment; DELETE FROM todo; DELETE FROM driver; DELETE FROM due_item; DELETE FROM odometer_reading; DELETE FROM log_entry; DELETE FROM compliance_record; DELETE FROM vehicle;");
        await using (await StartAsync(database, demoEnabled: true))
        {
        }

        Assert.Equal(first, (await QueryAsync(database, perOrganisation)).Select(r => ((string)r[0], (long)r[1])));
    }

    [Fact]
    public async Task ADatabaseTheOldVersionSeededWritesNothingMore()
    {
        // The live site: the four accounts and the old public Super Admin, which the old version wrote last as its
        // marker. The new marker is the organisation users, so the seed skips and no second set is tried.
        var database = await NewDatabaseAsync();
        await using (await StartAsync(database, demoEnabled: true))
        {
        }

        await ExecuteAsync(
            database,
            """
            INSERT INTO platform_user (id, email, display_name, password_hash, status, is_demo, created_at, updated_at)
            VALUES (@user, 'superadmin@demo.fleetcheck.test', 'Sam Super Admin', 'hash', 'Active', true, now(), now());
            """,
            new NpgsqlParameter("user", Guid.CreateVersion7()));

        var logs = new CapturingLoggerProvider();
        await using (await StartAsync(database, demoEnabled: true, logs))
        {
        }

        Assert.Contains("Demo data: already there", logs.Messages);
        Assert.DoesNotContain(logs.Entries, e => e.Level >= LogLevel.Warning && e.Category.Contains("Demo", StringComparison.Ordinal));
        Assert.Equal(2L, await CountAsync(database, "tenant"));
        Assert.Equal((long)DemoAccounts.All.Count, await CountAsync(database, "app_user"));
        Assert.Equal(1L, await CountAsync(database, "platform_user"));
    }

    [Fact]
    public async Task WithDemoModeOffNothingIsWritten()
    {
        var database = await NewDatabaseAsync();

        await using var _ = await StartAsync(database, demoEnabled: false);

        Assert.Equal(0L, await CountAsync(database, "tenant"));
        Assert.Equal(0L, await CountAsync(database, "app_user"));
        Assert.Equal(0L, await CountAsync(database, "platform_user"));
    }

    [Fact]
    public async Task ASeedThatFailsHalfwayLeavesNothingBehindAndTheApiStillStarts()
    {
        // B's Org User's email already belongs to another organisation's user, so the save of B's users
        // fails on the unique email index, after A and its users and organisation B were written.
        var database = await NewDatabaseAsync();
        var lastOrganisationEmail = _organisationAccounts[^1].Email;
        await ExecuteAsync(
            database,
            """
            INSERT INTO tenant (id, name, created_at, updated_at) VALUES (@tenant, 'Existing organisation', now(), now());
            INSERT INTO app_user (id, tenant_id, email, display_name, password_hash, status, created_at, updated_at)
            VALUES (@user, @tenant, @email, 'Existing user', 'hash', 'Active', now(), now());
            """,
            new("tenant", Guid.CreateVersion7()), new("user", Guid.CreateVersion7()), new("email", lastOrganisationEmail));

        await using var factory = await StartAsync(database, demoEnabled: true);

        Assert.Equal(1L, await CountAsync(database, "tenant"));
        Assert.Equal(1L, await CountAsync(database, "app_user"));
        Assert.Equal(0L, await CountAsync(database, "platform_user"));
        using var client = factory.CreateClient();
        using var health = await client.GetAsync(new Uri("/api/health", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
    }

    [Fact]
    public async Task ADemoOrganisationEmailHeldByAPlatformUserStopsTheSeed()
    {
        // Emails are unique across both user tables (SPEC 3.2); no index spans them, so the seeder checks.
        var database = await NewDatabaseAsync();
        await ExecuteAsync(
            database,
            """
            INSERT INTO platform_user (id, email, display_name, password_hash, status, created_at, updated_at)
            VALUES (@user, @email, 'Existing platform user', 'hash', 'Active', now(), now());
            """,
            new("user", Guid.CreateVersion7()), new("email", _organisationAccounts[0].Email));

        await using var _ = await StartAsync(database, demoEnabled: true);

        Assert.Equal(0L, await CountAsync(database, "tenant"));
        Assert.Equal(1L, await CountAsync(database, "platform_user"));
    }

    [Fact]
    public async Task TheLoginPageListsTheDemoAccountsWithThePublicPassword()
    {
        var database = await NewDatabaseAsync();
        await using var factory = await StartAsync(database, demoEnabled: true);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/api/auth/demo-accounts", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var accounts = (await response.Content.ReadFromJsonAsync<List<DemoAccountResponse>>())!;
        Assert.Equal(DemoAccounts.All.Select(a => a.Email), accounts.Select(a => a.Email));
        Assert.All(accounts, a => Assert.Equal(DemoAccounts.Password, a.Password));
        Assert.Equal(
            ["Organisation Admin", "Organisation User", "Driver", "Organisation Admin", "Organisation User"],
            accounts.Select(a => a.Role));
        Assert.Equal([DemoAccounts.OrganisationA, DemoAccounts.OrganisationA, DemoAccounts.OrganisationA, DemoAccounts.OrganisationB, DemoAccounts.OrganisationB], accounts.Select(a => a.Organisation));
    }

    [Fact]
    public async Task WithDemoModeOffTheDemoAccountsAreNotListed()
    {
        var database = await NewDatabaseAsync();
        await using var factory = await StartAsync(database, demoEnabled: false);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/api/auth/demo-accounts", UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task DemoModeIsOffByDefault()
    {
        // A deployment that does not turn demo mode on must not seed accounts with a public password.
        var database = await NewDatabaseAsync();
        await using var factory = await StartAsync(database, demoEnabled: null);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/api/auth/demo-accounts", UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(0L, await CountAsync(database, "platform_user"));
    }

    [Fact]
    public async Task TheDemoVehiclesTellTheDemoStoryWithDatesCountedFromToday()
    {
        // specs/demo-data.md, Data and criterion 2: each status the Demo v1 rules give (specs/compliance-engine.md)
        // is there on the day of the seed. Due soon is within 30 days or 1,000 km; overdue is after the expiry day.
        var database = await NewDatabaseAsync();
        await using (await StartAsync(database, demoEnabled: true))
        {
        }

        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(TimeProvider.System.GetUtcNow(), TimeZoneInfo.FindSystemTimeZoneById("Pacific/Auckland")).DateTime);
        var vehicles = (await QueryAsync(database, "SELECT v.plate, t.name, v.operational_status, v.jurisdiction_code, v.first_registered_nz FROM vehicle v JOIN tenant t ON t.id = v.tenant_id"))
            .ToDictionary(r => (string)r[0], r => (Organisation: (string)r[1], Status: (string)r[2], Jurisdiction: (string)r[3], FirstRegisteredNz: r[4] as DateOnly?));
        var latest = (await QueryAsync(
                database,
                """
                SELECT DISTINCT ON (v.plate, r.obligation_code) v.plate, r.obligation_code, r.expiry_date, r.end_odometer_km
                FROM compliance_record r JOIN vehicle v ON v.id = r.vehicle_id
                ORDER BY v.plate, r.obligation_code, r.issued_on DESC
                """))
            .ToDictionary(r => ((string)r[0], (string)r[1]), r => (Expiry: r[2] as DateOnly?, EndKm: r[3] as int?));
        var odometer = (await QueryAsync(database, "SELECT DISTINCT ON (v.plate) v.plate, o.reading_km FROM odometer_reading o JOIN vehicle v ON v.id = o.vehicle_id ORDER BY v.plate, o.recorded_at DESC"))
            .ToDictionary(r => (string)r[0], r => (int)r[1]);

        Assert.Equal(8, vehicles.Count(v => v.Value.Organisation == DemoAccounts.OrganisationA));
        Assert.Equal(7, vehicles.Count(v => v.Value.Organisation == DemoAccounts.OrganisationB));

        // Kauri Freight: overdue and not road legal (van's WoF), due soon by date and by distance, unknown (no
        // registration record), a new EV without a WoF record, one archived vehicle.
        Assert.Equal(today.AddDays(-9), latest[("KFT215", "Wof")].Expiry);
        Assert.InRange(latest[("KFT303", "Rego")].Expiry!.Value.DayNumber - today.DayNumber, 1, 30);
        Assert.InRange(latest[("KFT101", "Ruc")].EndKm!.Value - odometer["KFT101"], 1, 1_000);
        Assert.False(latest.ContainsKey(("KFT520", "Rego")));
        Assert.False(latest.ContainsKey(("KFT404", "Wof")));
        Assert.True(vehicles["KFT404"].FirstRegisteredNz >= new DateOnly(2026, 11, 1));
        Assert.Equal("Archived", vehicles["KFT099"].Status);

        // Every other obligation of an in-service Kauri Freight vehicle is OK: more than 30 days or 1,000 km away.
        var dueSoonOrWorse = new HashSet<(string, string)> { ("KFT215", "Wof"), ("KFT303", "Rego"), ("KFT101", "Ruc") };
        foreach (var ((plate, code), item) in latest.Where(l => vehicles[l.Key.Item1] is { Organisation: DemoAccounts.OrganisationA, Status: "InService" }))
        {
            if (!dueSoonOrWorse.Contains((plate, code)))
            {
                Assert.True(item.Expiry is { } expiry ? expiry > today.AddDays(30) : item.EndKm - odometer[plate] > 1_000, $"{plate} {code}");
            }
        }

        // Harbour Rentals: CoF due soon, Sydney registration due soon, an off-road van whose CoF is overdue, and the
        // Sydney vehicles with registration records only.
        Assert.InRange(latest[("HBR411", "Cof")].Expiry!.Value.DayNumber - today.DayNumber, 1, 30);
        Assert.InRange(latest[("NSW2CD", "Rego")].Expiry!.Value.DayNumber - today.DayNumber, 1, 30);
        Assert.True(latest[("HBR300", "Cof")].Expiry < today);
        Assert.Equal("OffRoad", vehicles["HBR300"].Status);
        Assert.Equal(["Rego"], latest.Keys.Where(k => vehicles[k.Item1].Jurisdiction == "AU-NSW").Select(k => k.Item2).Distinct());

        // The engine's own answer (specs/compliance-engine.md, Demo v1), calculated at the seed: the story's items have
        // the status it tells, every other item of an in-service Kauri Freight vehicle is OK, and each organisation has
        // OK, due soon and overdue items (Harbour Rentals has no vehicle with missing data, by the spec's list).
        var statuses = (await QueryAsync(database, "SELECT v.plate, d.obligation_code, d.status FROM due_item d JOIN vehicle v ON v.id = d.vehicle_id"))
            .ToDictionary(r => ((string)r[0], (string)r[1]), r => (string)r[2]);
        Assert.Equal("Overdue", statuses[("KFT215", "Wof")]);
        Assert.Equal("DueSoon", statuses[("KFT303", "Rego")]);
        Assert.Equal("DueSoon", statuses[("KFT101", "Ruc")]);
        Assert.Equal("MissingData", statuses[("KFT520", "Rego")]);
        Assert.Equal("Ok", statuses[("KFT404", "Wof")]);
        Assert.Equal("DueSoon", statuses[("HBR411", "Cof")]);
        Assert.Equal("DueSoon", statuses[("NSW2CD", "Rego")]);
        Assert.Equal("Overdue", statuses[("HBR300", "Cof")]);
        Assert.All(
            statuses.Where(d => vehicles[d.Key.Item1] is { Organisation: DemoAccounts.OrganisationA, Status: "InService" } && !dueSoonOrWorse.Contains(d.Key) && d.Key != ("KFT520", "Rego")),
            d => Assert.Equal("Ok", d.Value));
        foreach (var organisation in new[] { DemoAccounts.OrganisationA, DemoAccounts.OrganisationB })
        {
            var present = statuses.Where(d => vehicles[d.Key.Item1].Organisation == organisation).Select(d => d.Value).ToHashSet();
            Assert.Superset(new HashSet<string> { "Ok", "DueSoon", "Overdue" }, present);
        }

        // Real history: two or three records per obligation (the new EV has one), and several readings.
        var perObligation = await QueryAsync(database, "SELECT v.plate, count(*) FROM compliance_record r JOIN vehicle v ON v.id = r.vehicle_id GROUP BY v.plate, r.obligation_code");
        Assert.All(perObligation.Where(r => (string)r[0] != "KFT404"), r => Assert.InRange((long)r[1], 2L, 3L));
        Assert.All(await QueryAsync(database, "SELECT count(*) FROM odometer_reading GROUP BY vehicle_id"), r => Assert.InRange((long)r[0], 3L, 5L));
    }

    [Fact]
    public async Task WithoutVisitorChangesTheDemoVehiclesAreWrittenAgainOnlyWhenTheLastSeedIsMoreThanSevenDaysOld()
    {
        // specs/demo-data.md, criterion 1 and Data: with no visitor change, a start within 7 days changes nothing;
        // after that, the demo organisations' vehicles are replaced, with dates counted from the new today. Visitor
        // changes: ADemoOrganisationAVisitorChangedIsWrittenAgainAtTheNextStart.
        var database = await NewDatabaseAsync();
        await using (await StartAsync(database, demoEnabled: true))
        {
        }

        const string Ids = "SELECT v.id FROM vehicle v ORDER BY v.id";
        var seeded = (await QueryAsync(database, Ids)).Select(r => (Guid)r[0]).ToList();

        await ExecuteAsync(database, "UPDATE vehicle SET created_at = created_at - interval '6 days 23 hours' WHERE created_by IS NULL;");

        await using (await StartAsync(database, demoEnabled: true))
        {
        }

        Assert.Equal(seeded, (await QueryAsync(database, Ids)).Select(r => (Guid)r[0]));

        // Past 7 days for Kauri Freight only: its vehicles are replaced, Harbour Rentals' are not.
        await ExecuteAsync(
            database,
            "UPDATE vehicle v SET created_at = v.created_at - interval '2 hours' FROM tenant t WHERE t.id = v.tenant_id AND t.name = @name",
            new NpgsqlParameter("name", DemoAccounts.OrganisationA));
        var harbour = await QueryAsync(database, $"SELECT v.id FROM vehicle v JOIN tenant t ON t.id = v.tenant_id WHERE t.name = '{DemoAccounts.OrganisationB}' ORDER BY v.id");

        await using (await StartAsync(database, demoEnabled: true))
        {
        }

        var kauri = (await QueryAsync(database, $"SELECT v.id, v.plate, v.created_at FROM vehicle v JOIN tenant t ON t.id = v.tenant_id WHERE t.name = '{DemoAccounts.OrganisationA}'"))
            .Select(r => (Id: (Guid)r[0], Plate: (string)r[1], CreatedAt: (DateTime)r[2])).ToList();
        Assert.Equal(8, kauri.Count);
        Assert.DoesNotContain(kauri, v => seeded.Contains(v.Id));
        Assert.All(kauri, v => Assert.True(TimeProvider.System.GetUtcNow() - new DateTimeOffset(v.CreatedAt.ToUniversalTime()) < TimeSpan.FromMinutes(5)));
        Assert.Equal(harbour.Select(r => (Guid)r[0]), (await QueryAsync(database, $"SELECT v.id FROM vehicle v JOIN tenant t ON t.id = v.tenant_id WHERE t.name = '{DemoAccounts.OrganisationB}' ORDER BY v.id")).Select(r => (Guid)r[0]));

        Assert.Equal(15L, await CountAsync(database, "vehicle"));
    }

    [Fact]
    public async Task AnOlderDemoSetIsReplacedAtOnceEvenWithinSevenDays()
    {
        // The live site holds task 1's three seeded vehicles per organisation, seeded today: the next start replaces
        // them with the current set instead of waiting a week.
        var database = await NewDatabaseAsync();
        await using (await StartAsync(database, demoEnabled: true))
        {
        }

        await ExecuteAsync(database, "DELETE FROM todo WHERE vehicle_id IN (SELECT id FROM vehicle WHERE plate = 'KFT112'); DELETE FROM due_item WHERE vehicle_id IN (SELECT id FROM vehicle WHERE plate = 'KFT112'); DELETE FROM odometer_reading WHERE vehicle_id IN (SELECT id FROM vehicle WHERE plate = 'KFT112'); DELETE FROM compliance_record WHERE vehicle_id IN (SELECT id FROM vehicle WHERE plate = 'KFT112'); DELETE FROM vehicle WHERE plate = 'KFT112';");
        var harbour = await QueryAsync(database, $"SELECT v.id FROM vehicle v JOIN tenant t ON t.id = v.tenant_id WHERE t.name = '{DemoAccounts.OrganisationB}' ORDER BY v.id");

        await using (await StartAsync(database, demoEnabled: true))
        {
        }

        Assert.Equal(1L, (long)(await QueryAsync(database, "SELECT count(*) FROM vehicle WHERE plate = 'KFT112'"))[0][0]);
        Assert.Equal(15L, await CountAsync(database, "vehicle"));
        Assert.Equal(harbour.Select(r => (Guid)r[0]), (await QueryAsync(database, $"SELECT v.id FROM vehicle v JOIN tenant t ON t.id = v.tenant_id WHERE t.name = '{DemoAccounts.OrganisationB}' ORDER BY v.id")).Select(r => (Guid)r[0]));
    }

    [Fact]
    public async Task ASeededVehicleWithAnotherPlateIsNotTakenForAnOlderDemoSet()
    {
        // The older-set check counts seeded vehicles, not plates: changed plates written with nobody signed in (so not
        // a visitor's change, which sets off a reseed of its own) keep every vehicle within 7 days.
        var database = await NewDatabaseAsync();
        await using (await StartAsync(database, demoEnabled: true))
        {
        }

        await ExecuteAsync(database, "UPDATE vehicle SET plate = 'EDIT01' WHERE plate = 'KFT112'; UPDATE vehicle SET plate = 'EDIT02' WHERE plate = 'HBR410';");
        const string Ids = "SELECT id, plate FROM vehicle ORDER BY id";
        var before = (await QueryAsync(database, Ids)).Select(r => ((Guid)r[0], (string)r[1])).ToList();

        await using (await StartAsync(database, demoEnabled: true))
        {
        }

        Assert.Equal(before, (await QueryAsync(database, Ids)).Select(r => ((Guid)r[0], (string)r[1])));
    }

    [Theory]
    [InlineData("added a vehicle")]
    [InlineData("edited a vehicle")]
    [InlineData("added a record")]
    [InlineData("added a reading")]
    [InlineData("added a log entry")]
    [InlineData("added a photo")]
    [InlineData("closed a to-do")]
    [InlineData("renamed a driver")]
    [InlineData("ended an assignment")]
    public async Task ADemoOrganisationAVisitorChangedIsWrittenAgainAtTheNextStart(string change)
    {
        // specs/demo-data.md, Data and criterion 1: anything written by a signed-in user sets off a reseed of that
        // organisation at the next start, within the 7 days too; the other organisation is left alone. Each change is
        // stamped as the audit columns stamp a visitor's write (the walkthrough's own step, through the API, is in
        // TheWalkthroughsNewWofIsUndoneAtTheNextStart).
        var database = await NewDatabaseAsync();
        await using (await StartAsync(database, demoEnabled: true))
        {
        }

        var kauriBefore = await VehicleIdsAsync(database, DemoAccounts.OrganisationA);
        var harbourBefore = await VehicleIdsAsync(database, DemoAccounts.OrganisationB);
        var sql = change switch
        {
            "added a vehicle" => """
                INSERT INTO vehicle (id, tenant_id, plate, make, model, year, jurisdiction_code, use, gvm_kg, fuel_type, operational_status, created_at, updated_at, created_by, updated_by)
                SELECT gen_random_uuid(), u.tenant_id, 'VIS123', 'Suzuki', 'Swift', 2020, 'NZ', 'Private', 1000, 'Petrol', 'InService', now(), now(), u.id, u.id
                FROM app_user u WHERE u.email = @email
                """,
            "edited a vehicle" => "UPDATE vehicle SET plate = 'EDIT01', updated_by = (SELECT id FROM app_user WHERE email = @email) WHERE plate = 'KFT112'",
            "added a record" => "UPDATE compliance_record SET created_by = (SELECT id FROM app_user WHERE email = @email), updated_by = (SELECT id FROM app_user WHERE email = @email) WHERE id = (SELECT r.id FROM compliance_record r JOIN vehicle v ON v.id = r.vehicle_id WHERE v.plate = 'KFT215' LIMIT 1)",
            "added a reading" => "UPDATE odometer_reading SET created_by = (SELECT id FROM app_user WHERE email = @email), updated_by = (SELECT id FROM app_user WHERE email = @email) WHERE id = (SELECT r.id FROM odometer_reading r JOIN vehicle v ON v.id = r.vehicle_id WHERE v.plate = 'KFT215' LIMIT 1)",
            // Of a seeded record, so the reseed also shows that entries go before the records they refer to.
            "added a log entry" => """
                INSERT INTO log_entry (id, tenant_id, vehicle_id, type, status, compliance_record_id, date, amount, currency, payment_method, created_at, updated_at, created_by, updated_by)
                SELECT gen_random_uuid(), r.tenant_id, r.vehicle_id, 'Compliance', 'Active', r.id, r.issued_on, 80, 'NZD', 'Company', now(), now(), u.id, u.id
                FROM compliance_record r JOIN app_user u ON u.tenant_id = r.tenant_id WHERE u.email = @email LIMIT 1
                """,
            "added a photo" => """
                INSERT INTO attachment (id, tenant_id, compliance_record_id, file_name, type, size, status, created_at, updated_at, created_by, updated_by)
                SELECT gen_random_uuid(), r.tenant_id, r.id, 'wof.jpg', 'Jpeg', 10, 'Active', now(), now(), u.id, u.id
                FROM compliance_record r JOIN app_user u ON u.tenant_id = r.tenant_id WHERE u.email = @email LIMIT 1
                """,
            "closed a to-do" => "UPDATE todo SET updated_by = (SELECT id FROM app_user WHERE email = @email) WHERE id = (SELECT t.id FROM todo t JOIN vehicle v ON v.id = t.vehicle_id WHERE v.plate = 'KFT215' LIMIT 1)",
            "renamed a driver" => "UPDATE driver SET name = 'Edited', updated_by = (SELECT id FROM app_user WHERE email = @email) WHERE name = 'Mia Tane'",
            "ended an assignment" => "UPDATE vehicle_assignment SET end_date = start_date, updated_by = (SELECT id FROM app_user WHERE email = @email) WHERE end_date IS NULL AND vehicle_id = (SELECT id FROM vehicle WHERE plate = 'KFT101')",
            _ => throw new ArgumentOutOfRangeException(nameof(change)),
        };
        await ExecuteAsync(database, sql, new NpgsqlParameter("email", KauriAdmin.Email));

        await using (await StartAsync(database, demoEnabled: true))
        {
        }

        var kauriAfter = await VehicleIdsAsync(database, DemoAccounts.OrganisationA);
        Assert.Equal(kauriBefore.Count, kauriAfter.Count); // The visitor's own vehicle went with the rest.
        Assert.Empty(kauriAfter.Intersect(kauriBefore));
        Assert.Equal(harbourBefore, await VehicleIdsAsync(database, DemoAccounts.OrganisationB));
        Assert.Equal(0L, await CountAsync(database, "vehicle WHERE plate IN ('VIS123', 'EDIT01')"));

        // Written once, then quiet: the next start with no visitor change keeps the new set.
        await using (await StartAsync(database, demoEnabled: true))
        {
        }

        Assert.Equal(kauriAfter, await VehicleIdsAsync(database, DemoAccounts.OrganisationA));
    }

    [Fact]
    public async Task TheReseedDeletesTheFilesOfItsOrganisationOnly()
    {
        using var files = new FileTestData();
        var database = await NewDatabaseAsync();
        await using (await StartAsync(database, demoEnabled: true))
        {
        }

        // A photo on one record of Kauri Freight and one of Harbour Rentals; only Kauri's was added by a visitor.
        var rows = await QueryAsync(
            database,
            """
            INSERT INTO attachment (id, tenant_id, compliance_record_id, file_name, type, size, status, created_at, updated_at, created_by)
            SELECT DISTINCT ON (u.tenant_id) gen_random_uuid(), u.tenant_id, r.id, 'wof.jpg', 'Jpeg', 10, 'Active', now(), now(), CASE WHEN t.name = 'Kauri Freight' THEN u.id END
            FROM compliance_record r JOIN app_user u ON u.tenant_id = r.tenant_id JOIN tenant t ON t.id = u.tenant_id
            RETURNING tenant_id, id, created_by IS NOT NULL
            """);
        Assert.Equal(2, rows.Count);

        // And one of a vehicle of Kauri Freight, which has a small picture beside it.
        var ofVehicle = (await QueryAsync(
            database,
            """
            INSERT INTO attachment (id, tenant_id, vehicle_id, file_name, type, size, status, created_at, updated_at)
            SELECT gen_random_uuid(), tenant_id, id, 'van.jpg', 'Jpeg', 10, 'Active', now(), now() FROM vehicle WHERE plate = 'KFT215'
            RETURNING tenant_id, id, true
            """)).Single();
        foreach (var row in (List<object[]>)[.. rows, ofVehicle, [ofVehicle[0], $"{ofVehicle[1]}-small"]])
        {
            Directory.CreateDirectory(Path.Combine(files.Root, row[0].ToString()!));
            await File.WriteAllBytesAsync(Path.Combine(files.Root, row[0].ToString()!, row[1].ToString()!), FileTestData.Jpeg);
        }

        await using (await StartAsync(database, demoEnabled: true, settings: files.Settings))
        {
        }

        var kept = rows.Single(r => !(bool)r[2]);
        Assert.Equal([$"{kept[0]}/{kept[1]}"], files.Kept);
        Assert.Equal(1L, await CountAsync(database, "attachment"));
    }

    [Fact]
    public async Task TheWalkthroughsNewWofIsUndoneAtTheNextStart()
    {
        // The exit check's step: Kauri Freight's Org Admin adds a WoF record to the overdue van. It lasts through the
        // visit; the next start brings the overdue van back for the next visitor.
        var database = await NewDatabaseAsync();
        await using (var factory = await StartAsync(database, demoEnabled: true))
        {
            using var client = factory.CreateClient();
            using var login = await client.PostAsJsonAsync(new Uri("/api/auth/login", UriKind.Relative), new { email = KauriAdmin.Email, password = DemoAccounts.Password });
            var token = (await login.Content.ReadFromJsonAsync<AccessTokenResponse>())!.AccessToken;
            var van = (Guid)(await QueryAsync(database, "SELECT id FROM vehicle WHERE plate = 'KFT215'")).Single()[0];
            var today = DateOnly.FromDateTime(TimeProvider.System.GetUtcNow().UtcDateTime);

            using var request = new HttpRequestMessage(HttpMethod.Post, new Uri($"/api/vehicles/{van}/records", UriKind.Relative))
            {
                Content = JsonContent.Create(new { obligationCode = "wof", issuedOn = today.AddDays(-1), expiryDate = today.AddYears(1) }),
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var added = await client.SendAsync(request);
            Assert.Equal(HttpStatusCode.Created, added.StatusCode);
            Assert.Equal("Ok", await WofStatusOfTheVanAsync(database));
        }

        await using (await StartAsync(database, demoEnabled: true))
        {
        }

        Assert.Equal("Overdue", await WofStatusOfTheVanAsync(database));
        Assert.Equal(0L, await CountAsync(database, "compliance_record WHERE created_by IS NOT NULL"));
    }

    [Fact]
    public async Task TheReseedLeavesAnOrganisationWithoutItsDemoAccountsAlone()
    {
        // A customer organisation whose vehicles look like an old seed (created_by null, over 7 days old) and whose
        // user is not a demo account: no start deletes or writes anything there (tenant isolation).
        var database = await NewDatabaseAsync();
        var tenant = Guid.CreateVersion7();
        var vehicle = Guid.CreateVersion7();
        await ExecuteAsync(
            database,
            """
            INSERT INTO tenant (id, name, created_at, updated_at) VALUES (@tenant, 'Customer Ltd', now(), now());
            INSERT INTO app_user (id, tenant_id, email, display_name, password_hash, status, is_demo, created_at, updated_at)
            VALUES (@user, @tenant, 'fleet@customer.example.com', 'Customer Admin', 'hash', 'Active', false, now(), now());
            INSERT INTO vehicle (id, tenant_id, plate, make, model, year, jurisdiction_code, use, gvm_kg, fuel_type, operational_status, created_at, updated_at)
            VALUES (@vehicle, @tenant, 'KFT101', 'Isuzu', 'Elf', 2015, 'NZ', 'Commercial', 4500, 'Diesel', 'InService', now() - interval '30 days', now());
            INSERT INTO compliance_record (id, tenant_id, vehicle_id, obligation_code, issued_on, expiry_date, created_at, updated_at)
            VALUES (@record, @tenant, @vehicle, 'Cof', '2026-01-01', '2026-07-01', now() - interval '30 days', now());
            INSERT INTO odometer_reading (id, tenant_id, vehicle_id, reading_km, recorded_at, source, created_at, updated_at)
            VALUES (@reading, @tenant, @vehicle, 123456, now() - interval '30 days', 'Manual', now() - interval '30 days', now());
            """,
            new("tenant", tenant), new("user", Guid.CreateVersion7()), new("vehicle", vehicle), new("record", Guid.CreateVersion7()), new("reading", Guid.CreateVersion7()));

        // Twice: the first start seeds the demo organisations, the second finds them current.
        for (var i = 0; i < 2; i++)
        {
            await using (await StartAsync(database, demoEnabled: true))
            {
            }
        }

        Assert.Equal(
            [(object)vehicle, "KFT101", "Elf"],
            (await QueryAsync(database, $"SELECT id, plate, model FROM vehicle WHERE tenant_id = '{tenant}'")).Single());
        Assert.Equal(1L, (long)(await QueryAsync(database, $"SELECT count(*) FROM compliance_record WHERE tenant_id = '{tenant}'"))[0][0]);
        Assert.Equal(1L, (long)(await QueryAsync(database, $"SELECT count(*) FROM odometer_reading WHERE tenant_id = '{tenant}'"))[0][0]);
        Assert.Equal(16L, await CountAsync(database, "vehicle"));
    }

    [Fact]
    public async Task AReseedThatFailsHalfwayKeepsTheOldVehiclesAndTheApiStarts()
    {
        // The old vehicles are deleted and the new ones written in one transaction: a failure after the deletes (here a
        // test trigger refusing one of the new vehicles) leaves the old set as it was.
        var database = await NewDatabaseAsync();
        await using (await StartAsync(database, demoEnabled: true))
        {
        }

        const string Rows = "SELECT (SELECT count(*) FROM vehicle), (SELECT count(*) FROM compliance_record), (SELECT count(*) FROM odometer_reading), (SELECT string_agg(id::text, ',' ORDER BY id) FROM vehicle)";
        await ExecuteAsync(
            database,
            """
            UPDATE vehicle SET created_at = created_at - interval '8 days';
            CREATE FUNCTION refuse_kft520() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN RAISE EXCEPTION 'test: refused'; END $$;
            CREATE TRIGGER refuse_kft520 BEFORE INSERT ON vehicle FOR EACH ROW WHEN (NEW.plate = 'KFT520') EXECUTE FUNCTION refuse_kft520();
            """);
        var before = (await QueryAsync(database, Rows)).Single();
        var kauri = $"SELECT string_agg(v.id::text, ',' ORDER BY v.id) FROM vehicle v JOIN tenant t ON t.id = v.tenant_id WHERE t.name = '{DemoAccounts.OrganisationA}'";
        var kauriBefore = (string)(await QueryAsync(database, kauri))[0][0];

        await using (var factory = await StartAsync(database, demoEnabled: true))
        {
            using var client = factory.CreateClient();
            using var health = await client.GetAsync(new Uri("/api/health", UriKind.Relative));
            Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        }

        // Kauri Freight's reseed failed and kept its old rows; Harbour Rentals comes after it and waits for the next
        // start, so the totals are unchanged too.
        Assert.Equal(kauriBefore, (string)(await QueryAsync(database, kauri))[0][0]);
        var after = (await QueryAsync(database, Rows)).Single();
        Assert.Equal(before, after);
    }

    [Fact]
    public async Task EachDemoOrganisationHasDriversWithOneLinkedToItsOrganisationUserAlsoWhenSeededBeforeDriversExisted()
    {
        // specs/demo-data.md, Data (task 5): drivers with current and ended assignments. The live site's demo vehicles are
        // there without any drivers: the next start writes both again.
        var database = await NewDatabaseAsync();
        await using (await StartAsync(database, demoEnabled: true))
        {
        }

        await AssertDriversAsync(database);
        await ExecuteAsync(database, "DELETE FROM vehicle_assignment; DELETE FROM todo WHERE driver_id IS NOT NULL; DELETE FROM driver;");

        await using (await StartAsync(database, demoEnabled: true))
        {
        }

        await AssertDriversAsync(database);
    }

    [Fact]
    public async Task EachDemoOrganisationHasALicenceDueSoonAndAnExpiredOneAlsoWhenSeededBeforeLicencesExisted()
    {
        // specs/vehicles.md, "Driver licences and their reminder", Database.
        const string Licences = "SELECT t.name, o.priority FROM todo o JOIN tenant t ON t.id = o.tenant_id WHERE o.source = 'DriverLicence' AND o.status = 'Open' ORDER BY t.name DESC, o.priority";
        var database = await NewDatabaseAsync();
        await using (await StartAsync(database, demoEnabled: true))
        {
        }

        await ExecuteAsync(database, "DELETE FROM todo WHERE source = 'DriverLicence'; UPDATE driver SET licence_expires_on = NULL;");

        await using (await StartAsync(database, demoEnabled: true))
        {
        }

        Assert.Equal(
            [(DemoAccounts.OrganisationA, "High"), (DemoAccounts.OrganisationA, "Normal"), (DemoAccounts.OrganisationB, "High"), (DemoAccounts.OrganisationB, "Normal")],
            (await QueryAsync(database, Licences)).Select(r => ((string)r[0], (string)r[1])));
    }

    private static async Task AssertDriversAsync(string database)
    {
        var linked = await QueryAsync(
            database,
            """
            SELECT u.email, string_agg(v.plate, ',') FROM driver d
            JOIN app_user u ON u.id = d.user_id AND u.tenant_id = d.tenant_id
            JOIN vehicle_assignment a ON a.driver_id = d.id AND a.end_date IS NULL
            JOIN vehicle v ON v.id = a.vehicle_id
            GROUP BY u.email ORDER BY u.email
            """);
        Assert.Equal([("driver.a@demo.fleetcheck.test", "KFT202"), ("orguser.a@demo.fleetcheck.test", "KFT215"), ("orguser.b@demo.fleetcheck.test", "HBR410")], linked.Select(r => ((string)r[0], (string)r[1])));
        var perOrganisation = await QueryAsync(
            database,
            "SELECT count(DISTINCT d.id), count(*) FILTER (WHERE a.end_date IS NULL), count(a.end_date) FROM driver d JOIN vehicle_assignment a ON a.driver_id = d.id JOIN tenant t ON t.id = d.tenant_id GROUP BY t.name ORDER BY t.name DESC");
        Assert.Equal([(4L, 4L, 2L), (3L, 3L, 2L)], perOrganisation.Select(r => ((long)r[0], (long)r[1], (long)r[2])));
    }

    // A new, migrated database in the class's container.
    private static DemoAccount KauriAdmin =>
        DemoAccounts.All.First(a => a.Organisation == DemoAccounts.OrganisationA && a.RoleCode == SystemRoles.OrgAdmin);

    private static async Task<List<Guid>> VehicleIdsAsync(string database, string organisation) =>
        (await QueryAsync(database, $"SELECT v.id FROM vehicle v JOIN tenant t ON t.id = v.tenant_id WHERE t.name = '{organisation}' ORDER BY v.id"))
            .Select(r => (Guid)r[0]).ToList();

    private static async Task<string> WofStatusOfTheVanAsync(string database) =>
        (string)(await QueryAsync(database, "SELECT d.status FROM due_item d JOIN vehicle v ON v.id = d.vehicle_id WHERE v.plate = 'KFT215' AND d.obligation_code = 'Wof'")).Single()[0];

    private async Task<string> NewDatabaseAsync()
    {
        var builder = new NpgsqlConnectionStringBuilder(postgres.ConnectionString) { Database = $"demo_{Guid.NewGuid():N}" };
        await using (var connection = new NpgsqlConnection(postgres.ConnectionString))
        {
            await connection.OpenAsync();
            await using var create = new NpgsqlCommand($"CREATE DATABASE {builder.Database}", connection);
            await create.ExecuteNonQueryAsync();
        }

        await using var factory = new ApiFactory(builder.ConnectionString);
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>().Database.MigrateAsync();
        return builder.ConnectionString;
    }

    // Starts the API, which seeds during start-up when demo mode is on; returns it for requests.
    private static Task<ApiFactory> StartAsync(string database, bool? demoEnabled, ILoggerProvider? logs = null, IReadOnlyDictionary<string, string>? settings = null)
    {
        var factory = new ApiFactory(
            database,
            services =>
            {
                if (logs is not null)
                {
                    services.AddSingleton(logs);
                }
            },
            demoEnabled: demoEnabled,
            settings: settings);
        _ = factory.Services;
        return Task.FromResult(factory);
    }

    private static async Task<long> CountAsync(string database, string table) =>
        (long)(await QueryAsync(database, $"SELECT count(*) FROM {table}"))[0][0];

    private static async Task<List<object[]>> QueryAsync(string database, string sql)
    {
        await using var connection = new NpgsqlConnection(database);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync();
        var rows = new List<object[]>();
        while (await reader.ReadAsync())
        {
            var row = new object[reader.FieldCount];
            reader.GetValues(row);
            rows.Add(row);
        }

        return rows;
    }

    private static async Task ExecuteAsync(string database, string sql, params NpgsqlParameter[] parameters)
    {
        await using var connection = new NpgsqlConnection(database);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddRange(parameters);
        await command.ExecuteNonQueryAsync();
    }
}
