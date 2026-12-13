using FleetCheck.Domain.Tenants;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Npgsql;

namespace FleetCheck.Integration.Tests.Persistence;

/// <summary>docs/database.md, checked against a real PostgreSQL with the migrations applied.</summary>
public class DatabaseConventionTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private static readonly DateTimeOffset _start = new(2026, 12, 3, 9, 0, 0, TimeSpan.Zero);
    private readonly FakeTimeProvider _clock = new(_start);

    // The API with this test's fake clock, on a database with every migration applied.
    private async Task<ApiFactory> StartAsync()
    {
        var factory = new ApiFactory(postgres.ConnectionString, services => services.AddSingleton<TimeProvider>(_clock));
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>().Database.MigrateAsync();
        return factory;
    }

    [Fact]
    public async Task MigrationsMatchTheModel()
    {
        await using var factory = await StartAsync();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();

        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        Assert.False(db.Database.HasPendingModelChanges(), "The model has changes no migration covers; add a migration.");
    }

    [Fact]
    public async Task TenantTableHasTheConventionalColumns()
    {
        await using var factory = await StartAsync();
        await using var connection = new NpgsqlConnection(postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT column_name, data_type, is_nullable FROM information_schema.columns WHERE table_name = 'tenant' ORDER BY ordinal_position",
            connection);
        var columns = new List<string>();
        await using (var reader = await command.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                columns.Add($"{reader.GetString(0)} {reader.GetString(1)} {(reader.GetString(2) == "YES" ? "null" : "not null")}");
            }
        }

        Assert.Equal(
            [
                "id uuid not null",
                "name text not null",
                "created_at timestamp with time zone not null",
                "created_by uuid null",
                "updated_at timestamp with time zone not null",
                "updated_by uuid null",
                "time_zone text not null",

                // The organisation fields (FR-T1), nullable for the organisations written before them.
                "billing_email text null",
                "code text not null",
                "currency text null",
                "gst_number text null",
                "internal_notes text null",
                "jurisdiction_code text null",
                "legal_name text null",
                "nzbn text null",
                "physical_city text null",
                "physical_country text null",
                "physical_line1 text null",
                "physical_line2 text null",
                "physical_postcode text null",
                "physical_region text null",
                "postal_city text null",
                "postal_country text null",
                "postal_line1 text null",
                "postal_line2 text null",
                "postal_postcode text null",
                "postal_region text null",
                "primary_contact_email text null",
                "primary_contact_name text null",
                "primary_contact_phone text null",
                "status text not null",
                "status_reason text null", "max_file_size_mb integer not null",
            ],
            columns);
    }

    [Fact]
    public async Task KeysAreUuidVersion7()
    {
        await using var factory = await StartAsync();
        var id = await AddTenantAsync(factory, "Key check");

        Assert.Equal(7, id.Version);
    }

    [Fact]
    public async Task AuditColumnsAreSetOnCreateAndUpdate()
    {
        await using var factory = await StartAsync();
        var id = await AddTenantAsync(factory, "Audit check");
        _clock.Advance(TimeSpan.FromMinutes(5));

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
            var tenant = await db.Tenants.SingleAsync(t => t.Id == id);
            db.Entry(tenant).Property(nameof(Tenant.Name)).CurrentValue = "Audit check renamed";
            await db.SaveChangesAsync();
        }

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
            // The audit columns are shadow properties, so they are read with EF.Property in a projection.
            var audit = await db.Tenants.Where(t => t.Id == id)
                .Select(t => new
                {
                    CreatedAt = EF.Property<DateTimeOffset>(t, "CreatedAt"),
                    CreatedBy = EF.Property<Guid?>(t, "CreatedBy"),
                    UpdatedAt = EF.Property<DateTimeOffset>(t, "UpdatedAt"),
                    UpdatedBy = EF.Property<Guid?>(t, "UpdatedBy"),
                })
                .SingleAsync();

            Assert.Equal(_start, audit.CreatedAt);
            Assert.Equal(_start.AddMinutes(5), audit.UpdatedAt);
            // Nobody is signed in during a test like this, so the user columns stay null.
            Assert.Null(audit.CreatedBy);
            Assert.Null(audit.UpdatedBy);
        }
    }

    [Fact]
    public async Task AStaleUpdateFailsOnTheRowVersion()
    {
        await using var factory = await StartAsync();
        var id = await AddTenantAsync(factory, "Concurrency check");
        await using var first = factory.Services.CreateAsyncScope();
        await using var second = factory.Services.CreateAsyncScope();
        var firstDb = first.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
        var secondDb = second.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
        var firstCopy = await firstDb.Tenants.SingleAsync(t => t.Id == id);
        var secondCopy = await secondDb.Tenants.SingleAsync(t => t.Id == id);

        firstDb.Entry(firstCopy).Property(nameof(Tenant.Name)).CurrentValue = "First writer";
        await firstDb.SaveChangesAsync();
        secondDb.Entry(secondCopy).Property(nameof(Tenant.Name)).CurrentValue = "Second writer";

        // The second copy still has the xmin from before the first save.
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => secondDb.SaveChangesAsync());
    }

    private static async Task<Guid> AddTenantAsync(ApiFactory factory, string name)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
        var tenant = new Tenant(name);
        db.Tenants.Add(tenant);
        await db.SaveChangesAsync();
        return tenant.Id;
    }
}
