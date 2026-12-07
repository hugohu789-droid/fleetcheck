using FleetCheck.Application.Common;
using FleetCheck.Domain.Common;
using FleetCheck.Domain.Tenants;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace FleetCheck.Integration.Tests.Logs;

internal enum ProbeColour
{
    Red,
    Blue,
}

/// <summary>
/// A tenant-owned entity that exists only in these tests, with one property of each kind the audit log writes as
/// text (SPEC FR-L1): text, an enum, a date, an instant, a number, a flag, and nulls. The real business tables come
/// with later tasks; this one tests the audit interceptor now, through the app's own context and interceptors.
/// </summary>
internal sealed class AuditProbe : Entity, ITenantOwned
{
    public AuditProbe(string name) => Name = name;

    public Guid TenantId { get; private set; }

    public string Name { get; private set; }

    public ProbeColour Colour { get; private set; }

    public DateOnly? DueOn { get; private set; }

    public DateTimeOffset? SeenAt { get; private set; }

    public int Count { get; private set; }

    public bool Active { get; private set; }

    public void Set(string name, ProbeColour colour, DateOnly? dueOn, DateTimeOffset? seenAt, int count, bool active) =>
        (Name, Colour, DueOn, SeenAt, Count, Active) = (name, colour, dueOn, seenAt, count, active);

    public void Rename(string name) => Name = name;
}

/// <summary>Adds <see cref="AuditProbe"/> to the app's model before the app's own configuration runs.</summary>
internal sealed class AuditProbeModelCustomizer(ModelCustomizerDependencies dependencies) : RelationalModelCustomizer(dependencies)
{
    public override void Customize(ModelBuilder modelBuilder, DbContext context)
    {
        modelBuilder.Entity<AuditProbe>(probe =>
        {
            probe.ToTable("test_audit_probe");
            probe.HasOne<Tenant>().WithMany().HasForeignKey(p => p.TenantId);
            probe.HasIndex(p => p.TenantId);
            probe.Property(p => p.Colour).HasConversion<string>();
        });

        // Runs FleetCheckDbContext.OnModelCreating, which applies the conventions and the audit policy to it too.
        base.Customize(modelBuilder, context);
    }
}

/// <summary>
/// A database of its own whose schema comes from the model with <see cref="AuditProbe"/> (EnsureCreated, not the
/// migrations, so it has no triggers), with two organisations.
/// </summary>
internal sealed class AuditProbeDatabase : IAsyncDisposable
{
    private AuditProbeDatabase(ApiFactory factory, string connectionString, Guid tenantA, Guid tenantB)
    {
        Factory = factory;
        ConnectionString = connectionString;
        TenantA = tenantA;
        TenantB = tenantB;
    }

    public ApiFactory Factory { get; }

    public string ConnectionString { get; }

    public Guid TenantA { get; }

    public Guid TenantB { get; }

    /// <param name="configureDbContext">More options for the context, such as a command interceptor.</param>
    public static async Task<AuditProbeDatabase> CreateAsync(PostgresFixture postgres, string name, Action<DbContextOptionsBuilder>? configureDbContext = null)
    {
        var connectionString = new NpgsqlConnectionStringBuilder(postgres.ConnectionString) { Database = name }.ConnectionString;
        var factory = new ApiFactory(connectionString, services =>
            services.ConfigureDbContext<FleetCheckDbContext>(options =>
            {
                options.ReplaceService<IModelCustomizer, AuditProbeModelCustomizer>();
                configureDbContext?.Invoke(options);
            }));

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
        await db.Database.EnsureDeletedAsync();
        await db.Database.EnsureCreatedAsync();
        var a = new Tenant("Organisation A");
        var b = new Tenant("Organisation B");
        db.Tenants.AddRange(a, b);
        await db.SaveChangesAsync();
        return new AuditProbeDatabase(factory, connectionString, a.Id, b.Id);
    }

    /// <summary>Adds a probe in the organisation's scope and returns its ID.</summary>
    public async Task<Guid> AddProbeAsync(Guid tenantId, string name)
    {
        using var _ = TenantScope.For(tenantId);
        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
        var probe = new AuditProbe(name);
        db.Add(probe);
        await db.SaveChangesAsync();
        return probe.Id;
    }

    /// <summary>The probe's stored name and row version, read with no tenant filter.</summary>
    public async Task<(string Name, uint RowVersion)> StoredProbeAsync(Guid id)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT name, xmin FROM test_audit_probe WHERE id = @id", connection);
        command.Parameters.AddWithValue("id", id);
        await using var reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync(), "No probe with that ID.");
        return (reader.GetString(0), reader.GetFieldValue<uint>(1));
    }

    public ValueTask DisposeAsync() => Factory.DisposeAsync();
}
