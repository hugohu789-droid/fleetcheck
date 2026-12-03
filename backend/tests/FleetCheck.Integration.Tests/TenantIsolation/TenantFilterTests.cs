using System.Security.Claims;
using FleetCheck.Application.Common;
using FleetCheck.Domain.Tenants;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace FleetCheck.Integration.Tests.TenantIsolation;

/// <summary>
/// SPEC 7.1 rules 1, 2 and 7 and CLAUDE.md (Tenant isolation), against a real PostgreSQL: the current
/// tenant comes from the token or an explicit tenant scope, every query on a tenant-owned table is
/// limited to it, TenantId is set on save from it and never from input, and no tenant means an error,
/// not every organisation's rows.
/// </summary>
public sealed class TenantFilterTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
{
    private readonly CapturingLoggerProvider _logs = new();
    private ApiFactory _factory = null!; // Set in InitializeAsync, which xUnit runs before each test.
    private Guid _tenantA;
    private Guid _tenantB;
    private Guid _widgetA;
    private Guid _widgetB;

    public async Task InitializeAsync()
    {
        // A database of its own: its schema comes from the model with Widget, not from the migrations.
        var connectionString = new NpgsqlConnectionStringBuilder(postgres.ConnectionString) { Database = "tenant_filter" }.ConnectionString;
        _factory = new ApiFactory(connectionString, services =>
        {
            services.ConfigureDbContext<FleetCheckDbContext>(options =>
                options.ReplaceService<IModelCustomizer, WidgetModelCustomizer>());
            services.AddSingleton<ILoggerProvider>(_logs);
        });

        // Each test gets the schema fresh from the model (tenant and test_widget), and two
        // organisations with one widget each.
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
            await db.Database.EnsureDeletedAsync();
            await db.Database.EnsureCreatedAsync();
            var a = new Tenant("Organisation A");
            var b = new Tenant("Organisation B");
            db.Tenants.AddRange(a, b);
            await db.SaveChangesAsync();
            (_tenantA, _tenantB) = (a.Id, b.Id);
        }

        _widgetA = await AddWidgetAsync(_tenantA, "A's widget");
        _widgetB = await AddWidgetAsync(_tenantB, "B's widget");
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public void Dispose()
    {
        _factory.Dispose();
        _logs.Dispose();
    }

    [Fact]
    public async Task AQuerySeesOnlyTheCurrentTenantsRows()
    {
        using (TenantScope.For(_tenantA))
        {
            Assert.Equal([_widgetA], await WidgetIdsAsync());
        }

        using (TenantScope.For(_tenantB))
        {
            Assert.Equal([_widgetB], await WidgetIdsAsync());
        }
    }

    [Fact]
    public async Task AnotherTenantsRowIsNotFoundByItsId()
    {
        using var _ = TenantScope.For(_tenantA);
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();

        // Rule 7: B's widget looks exactly like an ID that does not exist.
        Assert.Null(await db.Set<Widget>().SingleOrDefaultAsync(w => w.Id == _widgetB));
        Assert.Null(await db.Set<Widget>().FindAsync(_widgetB));
    }

    [Fact]
    public async Task TheTenantComesFromTheSignedInUsersToken()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimNames.TenantId, _tenantB.ToString())], "Test")),
        };
        var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();

        Assert.Equal([_widgetB], await db.Set<Widget>().Select(w => w.Id).ToListAsync());
    }

    [Fact]
    public async Task AQueryWithNoTenantThrowsInsteadOfReturningEveryRow()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();

        await Assert.ThrowsAsync<TenantContextMissingException>(() => db.Set<Widget>().ToListAsync());
    }

    [Fact]
    public async Task TenantIdIsSetOnSaveFromTheCurrentTenantNotFromInput()
    {
        Guid id;
        using (TenantScope.For(_tenantA))
        {
            await using var scope = _factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
            var widget = new Widget("Claims to be B's");
            db.Add(widget);
            // As if TenantId had been copied from a request body.
            db.Entry(widget).Property(w => w.TenantId).CurrentValue = _tenantB;
            await db.SaveChangesAsync();
            id = widget.Id;
        }

        Assert.Equal(_tenantA, await StoredTenantOfAsync(id));
    }

    [Fact]
    public async Task SavingANewRowWithNoTenantThrows()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
        db.Add(new Widget("No tenant"));

        await Assert.ThrowsAsync<TenantContextMissingException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task UpdatingAnotherTenantsRowByItsIdFailsAndLeavesItUnchanged()
    {
        using (TenantScope.For(_tenantA))
        {
            await using var scope = _factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
            // Not loaded through the filter: a widget built from B's ID and attached as modified.
            var forged = new Widget("Overwritten by A");
            db.Entry(forged).Property(w => w.Id).CurrentValue = _widgetB;
            db.Update(forged);

            await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        }

        Assert.Equal("B's widget", await StoredNameOfAsync(_widgetB));
    }

    [Fact]
    public async Task AForgedUpdateCarryingTheCurrentTenantsIdFailsAndLeavesTheRowUnchanged()
    {
        using (TenantScope.For(_tenantA))
        {
            await using var scope = _factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
            // B's row ID with A's TenantId, so the entity looks like A's own row to anything that
            // only reads the entity.
            var forged = new Widget("Overwritten by A");
            db.Entry(forged).Property(w => w.Id).CurrentValue = _widgetB;
            db.Entry(forged).Property(w => w.TenantId).CurrentValue = _tenantA;
            db.Update(forged);

            await AssertSaveIsRefusedAsync(db);
        }

        Assert.Equal("B's widget", await StoredNameOfAsync(_widgetB));
        Assert.Equal(_tenantB, await StoredTenantOfAsync(_widgetB));
    }

    [Fact]
    public async Task AForgedUpdateWithTheRowsCurrentRowVersionFailsAndLeavesTheRowUnchanged()
    {
        // As above, but the forged entity also carries B's current xmin, as an update request that
        // sends the row version back for optimistic concurrency could. xmin values are transaction
        // IDs, which can be guessed, so the row version alone must not be what protects B's row.
        var rowVersion = await StoredRowVersionOfAsync(_widgetB);
        using (TenantScope.For(_tenantA))
        {
            await using var scope = _factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
            var forged = new Widget("Overwritten by A");
            db.Entry(forged).Property(w => w.Id).CurrentValue = _widgetB;
            db.Entry(forged).Property(w => w.TenantId).CurrentValue = _tenantA;
            db.Update(forged);
            db.Entry(forged).Property<uint>("RowVersion").OriginalValue = rowVersion;

            await AssertSaveIsRefusedAsync(db);
        }

        Assert.Equal("B's widget", await StoredNameOfAsync(_widgetB));
        Assert.Equal(_tenantB, await StoredTenantOfAsync(_widgetB));
    }

    [Fact]
    public async Task MovingARowToAnotherTenantFails()
    {
        using (TenantScope.For(_tenantA))
        {
            await using var scope = _factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
            var widget = await db.Set<Widget>().SingleAsync(w => w.Id == _widgetA);
            db.Entry(widget).Property(w => w.TenantId).CurrentValue = _tenantB;

            await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        }

        Assert.Equal(_tenantA, await StoredTenantOfAsync(_widgetA));
    }

    [Fact]
    public async Task ATenantScopeForAnotherTenantInsideASignedInRequestThrows()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimNames.TenantId, _tenantA.ToString())], "Test")),
        };
        var currentTenant = scope.ServiceProvider.GetRequiredService<ICurrentTenant>();

        using (TenantScope.For(_tenantA))
        {
            Assert.Equal(_tenantA, currentTenant.TenantId);
        }

        using (TenantScope.For(_tenantB))
        {
            Assert.Throws<InvalidOperationException>(() => currentTenant.TenantId);
        }
    }

    [Fact]
    public async Task PlatformQuerySeesEveryTenantAndIsLogged()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var platform = scope.ServiceProvider.GetRequiredService<IPlatformQuery>();

        var ids = await platform.AllTenants<Widget>("Test: count widgets").Select(w => w.Id).ToListAsync();

        Assert.Equal([_widgetA, _widgetB], ids.Order());
        Assert.Contains(_logs.Messages, m => m.Contains("Widget", StringComparison.Ordinal) && m.Contains("Test: count widgets", StringComparison.Ordinal));
    }

    private async Task<Guid> AddWidgetAsync(Guid tenantId, string name)
    {
        using var _ = TenantScope.For(tenantId);
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
        var widget = new Widget(name);
        db.Add(widget);
        await db.SaveChangesAsync();
        return widget.Id;
    }

    private async Task<List<Guid>> WidgetIdsAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
        return await db.Set<Widget>().Select(w => w.Id).ToListAsync();
    }

    // Reads the stored row past the filter, the way an operator would check the database.
    private async Task<Guid> StoredTenantOfAsync(Guid widgetId)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var platform = scope.ServiceProvider.GetRequiredService<IPlatformQuery>();
        return await platform.AllTenants<Widget>("Test: check stored tenant").Where(w => w.Id == widgetId).Select(w => w.TenantId).SingleAsync();
    }

    // The save must be refused by the ownership interceptor (InvalidOperationException) or by the
    // database matching no row (DbUpdateConcurrencyException); any other error, or none, fails.
    private static async Task AssertSaveIsRefusedAsync(FleetCheckDbContext db)
    {
        var error = await Record.ExceptionAsync(() => db.SaveChangesAsync());

        Assert.NotNull(error);
        Assert.True(error is InvalidOperationException or DbUpdateConcurrencyException,
            $"Expected the save to be refused, but it failed with {error.GetType().Name}: {error.Message}");
    }

    private async Task<uint> StoredRowVersionOfAsync(Guid widgetId)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var platform = scope.ServiceProvider.GetRequiredService<IPlatformQuery>();
        return await platform.AllTenants<Widget>("Test: read stored row version").Where(w => w.Id == widgetId).Select(w => EF.Property<uint>(w, "RowVersion")).SingleAsync();
    }

    private async Task<string> StoredNameOfAsync(Guid widgetId)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var platform = scope.ServiceProvider.GetRequiredService<IPlatformQuery>();
        return await platform.AllTenants<Widget>("Test: check stored name").Where(w => w.Id == widgetId).Select(w => w.Name).SingleAsync();
    }

    private sealed class CapturingLoggerProvider : ILoggerProvider
    {
        private readonly System.Collections.Concurrent.ConcurrentQueue<string> _messages = new();

        public IEnumerable<string> Messages => _messages;

        public ILogger CreateLogger(string categoryName) => new Logger(_messages);

        public void Dispose()
        {
        }

        private sealed class Logger(System.Collections.Concurrent.ConcurrentQueue<string> messages) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
                messages.Enqueue(formatter(state, exception));
        }
    }
}
