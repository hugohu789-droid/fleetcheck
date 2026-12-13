using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FleetCheck.Application.Common;
using FleetCheck.Application.Drivers;
using FleetCheck.Infrastructure.Persistence;
using FleetCheck.Integration.Tests.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace FleetCheck.Integration.Tests.Drivers;

/// <summary>Calls to the driver and assignment endpoints as one signed-in user.</summary>
internal sealed class DriverCalls(HttpClient client, string token)
{
    /// <summary>The organisations of the tests keep the default time zone.</summary>
    public static DateOnly Today(ApiFactory factory) => factory.Services.GetRequiredService<IBusinessDate>().Today;

    /// <summary>The caller disposes the response.</summary>
    /// <param name="body">Sent as JSON, or as it is when it is content already, such as a form with a file.</param>
    public async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, object? body = null)
    {
        using var request = new HttpRequestMessage(method, new Uri(path, UriKind.Relative));
        request.Content = body is null ? null : body as HttpContent ?? JsonContent.Create(body);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await client.SendAsync(request);
    }

    public Task<HttpResponseMessage> PostAsync(string path, object body) => SendAsync(HttpMethod.Post, path, body);

    public async Task<HttpStatusCode> StatusAsync(HttpMethod method, string path, object? body = null)
    {
        using var response = await SendAsync(method, path, body);
        return response.StatusCode;
    }

    /// <summary>GET, or the other method, expected to succeed.</summary>
    public async Task<T> ReadAsync<T>(string path, HttpMethod? method = null, object? body = null)
    {
        using var response = await SendAsync(method ?? HttpMethod.Get, path, body);
        Assert.True(response.IsSuccessStatusCode, $"{path}: {response.StatusCode} {await response.Content.ReadAsStringAsync()}");
        return await response.Content.ReadFromJsonAsync<T>() ?? throw new InvalidOperationException($"No body from {path}.");
    }

    public Task<DriverDetailResponse> DriverAsync(Guid id) => ReadAsync<DriverDetailResponse>($"/api/drivers/{id}");

    public Task<DriverDetailResponse> AddAsync(string name) => ReadAsync<DriverDetailResponse>("/api/drivers", HttpMethod.Post, new { name });

    public Task<DriverDetailResponse> LinkAsync(DriverDetailResponse driver, Guid? userId) =>
        ReadAsync<DriverDetailResponse>($"/api/drivers/{driver.Id}/user", HttpMethod.Put, new { userId, rowVersion = driver.RowVersion });

    public Task<VehicleAssignmentResponse> AssignAsync(Guid vehicleId, Guid driverId, DateOnly? startDate = null) =>
        ReadAsync<VehicleAssignmentResponse>("/api/vehicle-assignments", HttpMethod.Post, new { vehicleId, driverId, startDate });

    public Task<VehicleAssignmentResponse> EndAsync(Guid assignmentId, DateOnly? endDate = null) =>
        ReadAsync<VehicleAssignmentResponse>($"/api/vehicle-assignments/{assignmentId}/end", HttpMethod.Post, new { endDate });

    public static async Task AssertFieldErrorAsync(HttpResponseMessage response, string field)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await UserCalls.ReadJsonAsync(response)).GetProperty("errors");
        Assert.Equal([field], errors.EnumerateObject().Select(e => e.Name));
    }

    public static async Task AssertProblemTypeAsync(HttpResponseMessage response, HttpStatusCode status, string type)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal(type, (await UserCalls.ReadJsonAsync(response)).GetProperty("type").GetString());
    }

    /// <summary>How many assignments of the vehicle or driver are open, read in the organisation's scope.</summary>
    public static async Task<int> OpenAssignmentsAsync(ApiFactory factory, Guid tenantId)
    {
        using var _ = TenantScope.For(tenantId);
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>()
            .Set<Domain.Drivers.VehicleAssignment>().CountAsync(a => a.EndDate == null);
    }

    /// <summary>Holds the row while the requests start in order, each waiting for a lock, then lets it go.</summary>
    /// <param name="waiting">The table the waiting statements name.</param>
    public static async Task<HttpStatusCode[]> WhileLockedAsync(
        string connectionString, string table, Guid id, string waiting, params Func<Task<HttpStatusCode>>[] requests)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using (var command = new NpgsqlCommand($"SELECT 1 FROM {table} WHERE id = @id FOR UPDATE", connection, transaction))
        {
            command.Parameters.AddWithValue("id", id);
            await command.ExecuteScalarAsync();
        }

        var running = new List<Task<HttpStatusCode>>();
        foreach (var request in requests)
        {
            running.Add(Task.Run(request));
            await TestDatabases.WaitForLockWaitsAsync(connectionString, waiting, running.Count);
        }

        await transaction.CommitAsync();
        return await Task.WhenAll(running);
    }
}
