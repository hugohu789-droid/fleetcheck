using FleetCheck.Application.Common;
using FleetCheck.Domain.Authorization;
using FleetCheck.Domain.Tenants;
using FleetCheck.Domain.Users;
using FleetCheck.Infrastructure.Persistence;
using FleetCheck.Integration.Tests.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FleetCheck.Integration.Tests.TenantIsolation;

/// <summary>
/// SPEC 7.1 on the first real tenant-owned tables, app_user and user_role, against the migrated
/// database: an organisation sees only its own users, and the database refuses a role row that links
/// to another organisation's user, even when the request is forged to look like the current
/// organisation's own (CLAUDE.md, Tenant isolation).
/// </summary>
public sealed class UserTenantTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
{
    private const string _hash = "AQAAAAIAAYagAAAAEExampleHashOnly";
    private ApiFactory _factory = null!; // Set in InitializeAsync, which xUnit runs before each test.
    private Guid _tenantA;
    private Guid _tenantB;
    private Guid _userA;
    private Guid _userB;

    public async Task InitializeAsync()
    {
        _factory = new ApiFactory(postgres.ConnectionString);
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
            await db.Database.MigrateAsync();
            var a = new Tenant("Organisation A");
            var b = new Tenant("Organisation B");
            db.Tenants.AddRange(a, b);
            await db.SaveChangesAsync();
            (_tenantA, _tenantB) = (a.Id, b.Id);
            await AuthTestData.AddRolesAsync(db, a.Id);
            await AuthTestData.AddRolesAsync(db, b.Id);
        }

        // A fresh address per test, because the tests share one database.
        _userA = await AddUserAsync(_tenantA, $"a-{Guid.CreateVersion7()}@example.com");
        _userB = await AddUserAsync(_tenantB, $"b-{Guid.CreateVersion7()}@example.com");
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task AnOrganisationSeesOnlyItsOwnUsers()
    {
        using var _ = TenantScope.For(_tenantA);
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();

        var ids = await db.Set<AppUser>().Select(u => u.Id).ToListAsync();

        Assert.Contains(_userA, ids);
        Assert.DoesNotContain(_userB, ids);
        Assert.Null(await db.Set<AppUser>().FindAsync(_userB));
    }

    [Fact]
    public async Task ARoleForAnotherOrganisationsUserIsRefusedByTheDatabase()
    {
        using (TenantScope.For(_tenantA))
        {
            await using var scope = _factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
            var orgAdmin = await db.Set<OrganisationRole>().SingleAsync(r => r.Code == "org_admin");

            // Forged: B's user ID, saved by A, so the row gets A's tenant_id. Only the composite foreign
            // key (tenant_id, app_user_id) to app_user (tenant_id, id) can see the two do not belong together.
            db.Add(new UserRole(_userB, orgAdmin));

            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }

        using (TenantScope.For(_tenantB))
        {
            await using var scope = _factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
            Assert.False(await db.Set<UserRole>().AnyAsync(r => r.AppUserId == _userB));
        }
    }

    [Fact]
    public async Task AnotherOrganisationsRoleForAnOwnUserIsRefusedByTheDatabase()
    {
        OrganisationRole roleOfB;
        using (TenantScope.For(_tenantB))
        {
            await using var scope = _factory.Services.CreateAsyncScope();
            roleOfB = await scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>().Set<OrganisationRole>().AsNoTracking().SingleAsync(r => r.Code == "org_admin");
        }

        using var _ = TenantScope.For(_tenantA);
        await using var scopeA = _factory.Services.CreateAsyncScope();
        var db = scopeA.ServiceProvider.GetRequiredService<FleetCheckDbContext>();

        // Forged: B's role for A's user. Only the composite foreign key (tenant_id, organisation_role_id) can see it.
        db.Add(new UserRole(_userA, roleOfB));

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task ARoleForTheOrganisationsOwnUserIsSaved()
    {
        using var _ = TenantScope.For(_tenantA);
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
        var orgUser = await db.Set<OrganisationRole>().SingleAsync(r => r.Code == "org_user");

        db.Add(new UserRole(_userA, orgUser));
        await db.SaveChangesAsync();

        Assert.True(await db.Set<UserRole>().AnyAsync(r => r.AppUserId == _userA && r.OrganisationRoleId == orgUser.Id));
    }

    [Fact]
    public async Task AnEmailIsUniqueWithinAnOrganisation()
    {
        var email = $"same-{Guid.CreateVersion7()}@example.com";
        await AddUserAsync(_tenantA, email);

        await Assert.ThrowsAsync<DbUpdateException>(() => AddUserAsync(_tenantA, email.ToUpperInvariant()));
    }

    private async Task<Guid> AddUserAsync(Guid tenantId, string email)
    {
        using var _ = TenantScope.For(tenantId);
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
        var user = new AppUser(email, "Test user", _hash);
        db.Add(user);
        await db.SaveChangesAsync();
        return user.Id;
    }
}
