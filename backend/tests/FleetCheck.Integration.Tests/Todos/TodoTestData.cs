using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using FleetCheck.Application.Common;
using FleetCheck.Application.Todos;
using FleetCheck.Integration.Tests.Users;
using FleetCheck.Integration.Tests.Vehicles;

namespace FleetCheck.Integration.Tests.Todos;

/// <summary>A settable "today", the same in every time zone unless a test gives Sydney its own.</summary>
internal sealed class FixedBusinessDate(DateOnly date) : IBusinessDate
{
    public DateOnly Date { get; set; } = date;

    public DateOnly Today => Date;

    /// <summary>Sydney's date, for the hours when Auckland is already on the next day.</summary>
    public DateOnly? InSydney { get; set; }

    public DateOnly TodayIn(string timeZone) => timeZone == "Australia/Sydney" ? InSydney ?? Date : Date;
}

/// <summary>Calls of the to-do endpoints (specs/todos.md, Demo v1).</summary>
internal static class TodoCalls
{
    public static async Task<PagedResponse<TodoResponse>> ListAsync(HttpClient client, string token, string query = "")
    {
        using var response = await UserCalls.GetAsync(client, token, $"/api/todos{query}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<PagedResponse<TodoResponse>>()
            ?? throw new InvalidOperationException("No body in the to-dos response.");
    }

    /// <summary>POST /api/todos/{id}/done or /dismiss with the row version; the caller disposes the response.</summary>
    public static Task<HttpResponseMessage> CloseAsync(HttpClient client, string? token, Guid id, string action, uint rowVersion) =>
        VehicleTestData.SendAsync(client, token, HttpMethod.Post, $"/api/todos/{id}/{action}", new JsonObject { ["rowVersion"] = rowVersion });

    public static async Task<TodoResponse> ReadAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<TodoResponse>() ?? throw new InvalidOperationException("No body in the to-do response.");
}
