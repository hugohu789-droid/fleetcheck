using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FleetCheck.Application.Common;
using FleetCheck.Application.Users;
using FleetCheck.Application.Vehicles;
using FleetCheck.Domain.Authorization;
using FleetCheck.Domain.Logs;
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

    /// <summary>PUT /api/users/{id} with the body as JSON; the caller disposes the response.</summary>
    public static async Task<HttpResponseMessage> PutAsync(HttpClient client, string? token, Guid id, object body)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, new Uri($"/api/users/{id}", UriKind.Relative))
        {
            Content = JsonContent.Create(body),
        };
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return await client.SendAsync(request);
    }

    /// <summary>
    /// PUT /api/users/{id} with the body as JSON text, sent as written, so a test can send a JSON escape for a
    /// NUL or an unpaired surrogate exactly as a client could; the caller disposes the response.
    /// </summary>
    public static async Task<HttpResponseMessage> PutJsonAsync(HttpClient client, string? token, Guid id, string json)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, new Uri($"/api/users/{id}", UriKind.Relative))
        {
            Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json"),
        };
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return await client.SendAsync(request);
    }

    /// <summary>The JSON escape a client writes for one UTF-16 code unit, such as a NUL or half a surrogate pair.</summary>
    public static string JsonEscape(int codeUnit) => $"\\u{codeUnit:x4}";

    /// <summary>The user as GET /api/users/{id} answers it now.</summary>
    public static async Task<UserResponse> GetOneAsync(HttpClient client, string token, Guid id)
    {
        using var response = await GetAsync(client, token, $"/api/users/{id}");
        response.EnsureSuccessStatusCode();
        return await ReadUserAsync(response);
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
        var users = await db.Set<AppUser>().AsNoTracking()
            .Select(u => new { User = u, RowVersion = EF.Property<uint>(u, "RowVersion") })
            .ToListAsync();
        var roles = await db.Set<UserRole>().AsNoTracking()
            .Join(db.Set<OrganisationRole>().AsNoTracking(), ur => ur.OrganisationRoleId, r => r.Id, (ur, r) => new { ur.AppUserId, Role = new UserRoleResponse(r.Id, r.Code, r.Name) })
            .ToListAsync();
        // "Last signed in at" is the user's latest successful sign-in in the security log (UserQueries).
        var signIns = (await db.Set<SecurityLogEntry>().AsNoTracking()
                .Where(l => l.Event == SecurityEventType.SignInSucceeded && l.AppUserId != null)
                .GroupBy(l => l.AppUserId!.Value)
                .Select(g => new { Id = g.Key, Last = g.Max(l => l.OccurredAt) })
                .ToListAsync())
            .ToDictionary(x => x.Id, x => (DateTimeOffset?)x.Last);

        return users
            .OrderBy(x => x.User.DisplayName, StringComparer.Ordinal)
            .ThenBy(x => x.User.Email, StringComparer.Ordinal)
            .ThenBy(x => x.User.Id)
            .Select(x => new UserResponse(
                x.User.Id,
                x.User.Email,
                x.User.DisplayName,
                x.User.Phone,
                x.User.JobTitle,
                ApiCodes.Of(x.User.Status),
                roles.Where(r => r.AppUserId == x.User.Id).Select(r => r.Role).OrderBy(r => r.Name, StringComparer.Ordinal).ToList(),
                x.User.IsDemo,
                x.User.MustChangePassword,
                signIns.GetValueOrDefault(x.User.Id),
                x.User.DisabledAt,
                x.RowVersion))
            .ToList();
    }
}
