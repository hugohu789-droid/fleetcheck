using System.Net.Http.Headers;
using System.Net.Http.Json;
using FleetCheck.Application.Auth;
using FleetCheck.Application.Authorization;
using FleetCheck.Application.Common;
using FleetCheck.Domain.Authorization;
using FleetCheck.Domain.Tenants;
using FleetCheck.Domain.Users;
using FleetCheck.Infrastructure.Persistence;
using FleetCheck.Infrastructure.Roles;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace FleetCheck.Integration.Tests.Auth;

/// <summary>
/// Two organisations and a platform user for the sign-in tests: A's Org Admin, A's Org User, A's
/// disabled user, B's Org Admin and a Super Admin. Every account has <see cref="Password"/>. Emails are
/// fresh per instance, because the tests share one database.
/// </summary>
internal sealed class AuthTestData
{
    public const string Password = "Test-only-password-1";

    private static readonly PasswordHasher<object> _hasher = new();

    private AuthTestData()
    {
    }

    public Guid TenantA { get; private set; }
    public Guid TenantB { get; private set; }

    // Unique per run, so a test can tell this instance's organisations from the other tests' in the shared database.
    public string OrganisationAName { get; private set; } = null!; // Set in CreateAsync before it returns.
    public string OrganisationBName { get; private set; } = null!; // As above.
    public TestAccount OrgAdminA { get; private set; } = null!; // Set in CreateAsync before it returns.
    public TestAccount OrgUserA { get; private set; } = null!; // As above.
    public TestAccount DisabledA { get; private set; } = null!; // As above.
    public TestAccount OrgAdminB { get; private set; } = null!; // As above.
    public TestAccount SuperAdmin { get; private set; } = null!; // As above.
    public TestAccount OtherSuperAdmin { get; private set; } = null!; // As above.

    public static async Task<AuthTestData> CreateAsync(ApiFactory factory, string connectionString)
    {
        var data = new AuthTestData();
        var run = Guid.CreateVersion7().ToString("N");
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
            await db.Database.MigrateAsync();
            (data.OrganisationAName, data.OrganisationBName) = ($"Organisation A {run}", $"Organisation B {run}");
            var a = new Tenant(data.OrganisationAName);
            var b = new Tenant(data.OrganisationBName);
            db.Tenants.AddRange(a, b);
            await db.SaveChangesAsync();
            (data.TenantA, data.TenantB) = (a.Id, b.Id);
            await AddRolesAsync(db, a.Id);
            await AddRolesAsync(db, b.Id);
        }

        data.OrgAdminA = await AddAppUserAsync(factory, data.TenantA, $"admin-a-{run}@example.com", SystemRoles.OrgAdmin);
        data.OrgUserA = await AddAppUserAsync(factory, data.TenantA, $"user-a-{run}@example.com", SystemRoles.OrgUser);
        data.DisabledA = await AddAppUserAsync(factory, data.TenantA, $"disabled-a-{run}@example.com", SystemRoles.OrgUser);
        data.OrgAdminB = await AddAppUserAsync(factory, data.TenantB, $"admin-b-{run}@example.com", SystemRoles.OrgAdmin);
        data.SuperAdmin = await AddPlatformUserAsync(factory, $"super-{run}@example.com");
        data.OtherSuperAdmin = await AddPlatformUserAsync(factory, $"other-super-{run}@example.com");

        await DisableAsync(connectionString, data.DisabledA);
        return data;
    }

    /// <summary>The organisation's copies of the role templates, as creating an organisation adds them.</summary>
    public static async Task AddRolesAsync(FleetCheckDbContext db, Guid tenantId)
    {
        using var _ = TenantScope.For(tenantId);
        await db.CopyRoleTemplatesAsync(CancellationToken.None);
        await db.SaveChangesAsync();
    }

    /// <summary>The ID of the organisation's role with the code.</summary>
    public static async Task<Guid> RoleIdAsync(ApiFactory factory, Guid tenantId, string code)
    {
        using var _ = TenantScope.For(tenantId);
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>().Set<OrganisationRole>()
            .Where(r => r.Code == code).Select(r => r.Id).SingleAsync();
    }

    /// <summary>The ID of the platform's Super Admin role.</summary>
    public static async Task<Guid> PlatformRoleIdAsync(ApiFactory factory)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>().Set<Role>()
            .Where(r => r.Code == SystemRoles.SuperAdmin).Select(r => r.Id).SingleAsync();
    }

    /// <summary>
    /// Sets the account's status to Disabled. Domain has no way to disable a user yet (FR-U1 comes later),
    /// so the status is set in the table.
    /// </summary>
    public static async Task DisableAsync(string connectionString, TestAccount account)
    {
        var table = account.TenantId is null ? "platform_user" : "app_user";
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"UPDATE {table} SET status = 'Disabled' WHERE id = @id", connection);
        command.Parameters.AddWithValue("id", account.Id);
        Assert.Equal(1, await command.ExecuteNonQueryAsync());
    }

    public static string Hash(string password) => _hasher.HashPassword(new object(), password);

    /// <summary>Signs in through the API and returns the access token.</summary>
    public static async Task<string> SignInAsync(HttpClient client, TestAccount account)
    {
        using var response = await client.PostAsJsonAsync(new Uri("/api/auth/login", UriKind.Relative), new { email = account.Email, password = Password });
        response.EnsureSuccessStatusCode();
        var token = await response.Content.ReadFromJsonAsync<AccessTokenResponse>();
        return token?.AccessToken ?? throw new InvalidOperationException("No token in the sign-in response.");
    }

    /// <summary>GET /api/auth/me with the given token (none when null).</summary>
    public static async Task<HttpResponseMessage> GetMeAsync(HttpClient client, string? token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/api/auth/me", UriKind.Relative));
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return await client.SendAsync(request);
    }

    /// <summary>A demo account (FR-A4) of <paramref name="tenantId"/>, an Org Admin, with <see cref="Password"/>.</summary>
    public static Task<TestAccount> AddDemoAppUserAsync(ApiFactory factory, Guid tenantId) =>
        AddAppUserAsync(factory, tenantId, $"demo-{Guid.CreateVersion7():N}@example.com", SystemRoles.OrgAdmin, isDemo: true);

    /// <summary>A user of <paramref name="tenantId"/> with <see cref="Password"/>, a fresh email and the display name given.</summary>
    public static Task<TestAccount> AddNamedAppUserAsync(ApiFactory factory, Guid tenantId, string displayName, string roleCode) =>
        AddAppUserAsync(factory, tenantId, $"named-{Guid.CreateVersion7():N}@example.com", roleCode, displayName: displayName);

    private static async Task<TestAccount> AddAppUserAsync(ApiFactory factory, Guid tenantId, string email, string roleCode, bool isDemo = false, string? displayName = null)
    {
        using var _ = TenantScope.For(tenantId);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
        var role = await db.Set<OrganisationRole>().SingleAsync(r => r.Code == roleCode);
        var user = new AppUser(email, displayName ?? $"User {email}", Hash(Password), isDemo);
        db.Add(user);
        db.Add(new UserRole(user.Id, role));
        await db.SaveChangesAsync();
        return new TestAccount(user.Id, tenantId, email, roleCode);
    }

    /// <summary>A demo Super Admin (FR-A4) with <see cref="Password"/>.</summary>
    public static Task<TestAccount> AddDemoPlatformUserAsync(ApiFactory factory) =>
        AddPlatformUserAsync(factory, $"demo-super-{Guid.CreateVersion7():N}@example.com", isDemo: true);

    private static async Task<TestAccount> AddPlatformUserAsync(ApiFactory factory, string email, bool isDemo = false)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
        var role = await db.Set<Role>().SingleAsync(r => r.Code == SystemRoles.SuperAdmin);
        var user = new PlatformUser(email, $"User {email}", Hash(Password), isDemo);
        db.Add(user);
        db.Add(new PlatformUserRole(user.Id, role));
        await db.SaveChangesAsync();
        return new TestAccount(user.Id, TenantId: null, email, SystemRoles.SuperAdmin);
    }
}

/// <param name="TenantId">Null for the platform user.</param>
internal sealed record TestAccount(Guid Id, Guid? TenantId, string Email, string RoleCode)
{
    public IReadOnlyList<string> Permissions => SystemRoles.All.Single(r => r.Code == RoleCode).Permissions;
}
