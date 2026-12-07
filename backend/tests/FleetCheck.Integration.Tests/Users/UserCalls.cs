using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FleetCheck.Application.Common;
using FleetCheck.Application.Users;
using FleetCheck.Domain.Authorization;
using FleetCheck.Domain.Users;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FleetCheck.Integration.Tests.Users;

/// <summary>Calls to the users endpoints, and the users an organisation has, read straight from the database.</summary>
internal static class UserCalls
{
    /// <summary>GET with the given token (none when null); the caller disposes the response.</summary>
    public static async Task<HttpResponseMessage> GetAsync(HttpClient client, string? token, string path)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(path, UriKind.Relative));
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return await client.SendAsync(request);
    }

    public static async Task<PagedResponse<UserResponse>> ReadPageAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<PagedResponse<UserResponse>>()
        ?? throw new InvalidOperationException("No body in the users response.");

    public static async Task<UserResponse> ReadUserAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<UserResponse>()
        ?? throw new InvalidOperationException("No body in the user response.");

    public static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>();

    /// <summary>
    /// Every user of the organisation as the API should answer them, read in its own tenant scope when the test
    /// runs, in the API's order: display name, then email, then ID. Sorted ordinally here, so tests use names whose
    /// order is the same in the database's collation (plain letters, one case pattern).
    /// </summary>
    public static async Task<List<UserResponse>> ExpectedAsync(ApiFactory factory, Guid tenantId)
    {
        using var _ = TenantScope.For(tenantId);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
        var users = await db.Set<AppUser>().AsNoTracking().ToListAsync();
        var roles = await db.Set<UserRole>().AsNoTracking()
            .Join(db.Set<Role>().AsNoTracking(), ur => ur.RoleId, r => r.Id, (ur, r) => new { ur.AppUserId, r.Code })
            .ToListAsync();

        return users
            .OrderBy(u => u.DisplayName, StringComparer.Ordinal)
            .ThenBy(u => u.Email, StringComparer.Ordinal)
            .ThenBy(u => u.Id)
            .Select(u => new UserResponse(
                u.Id,
                u.Email,
                u.DisplayName,
                u.Status.ToString(),
                roles.Where(r => r.AppUserId == u.Id).Select(r => r.Code).Order(StringComparer.Ordinal).ToList(),
                u.IsDemo))
            .ToList();
    }
}
