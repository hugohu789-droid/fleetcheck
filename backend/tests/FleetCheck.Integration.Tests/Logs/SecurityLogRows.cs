using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Npgsql;

namespace FleetCheck.Integration.Tests.Logs;

/// <summary>A row of <c>security_log</c> or <c>platform_security_log</c>, read straight from the table.</summary>
/// <param name="Table">Which table it is in.</param>
/// <param name="TenantId">Null in <c>platform_security_log</c>.</param>
/// <param name="UserId"><c>app_user_id</c> or <c>platform_user_id</c>.</param>
internal sealed record SecurityLogRow(
    string Table,
    Guid? TenantId,
    Guid? UserId,
    string Event,
    string? Reason,
    IPAddress? ClientIp,
    string? UserAgent,
    DateTimeOffset OccurredAt,
    DateTimeOffset CreatedAt,
    Guid? CreatedBy,
    DateTimeOffset UpdatedAt,
    Guid? UpdatedBy);

internal static class SecurityLogRows
{
    /// <summary>Every row in both tables whose user agent is <paramref name="userAgent"/>.</summary>
    public static Task<List<SecurityLogRow>> WithUserAgentAsync(string connectionString, string userAgent) =>
        ReadAsync(connectionString, "user_agent = @value", userAgent);

    /// <summary>Every row in both tables about <paramref name="userId"/>.</summary>
    public static Task<List<SecurityLogRow>> OfUserAsync(string connectionString, Guid userId) =>
        ReadAsync(connectionString, "user_id = @value", userId);

    private static async Task<List<SecurityLogRow>> ReadAsync(string connectionString, string where, object value)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            $"""
             SELECT * FROM (
                 SELECT 'security_log' AS log_table, tenant_id, app_user_id AS user_id, event, reason, client_ip, user_agent,
                        occurred_at, created_at, created_by, updated_at, updated_by FROM security_log
                 UNION ALL
                 SELECT 'platform_security_log', NULL, platform_user_id, event, reason, client_ip, user_agent,
                        occurred_at, created_at, created_by, updated_at, updated_by FROM platform_security_log
             ) AS log WHERE {where} ORDER BY occurred_at
             """,
            connection);
        command.Parameters.AddWithValue("value", value);
        await using var reader = await command.ExecuteReaderAsync();
        var rows = new List<SecurityLogRow>();
        while (await reader.ReadAsync())
        {
            rows.Add(new SecurityLogRow(
                reader.GetString(0),
                reader.IsDBNull(1) ? null : reader.GetGuid(1),
                reader.IsDBNull(2) ? null : reader.GetGuid(2),
                reader.GetString(3),
                reader.IsDBNull(4) ? null : reader.GetString(4),
                reader.IsDBNull(5) ? null : reader.GetFieldValue<IPAddress>(5),
                reader.IsDBNull(6) ? null : reader.GetString(6),
                reader.GetFieldValue<DateTimeOffset>(7),
                reader.GetFieldValue<DateTimeOffset>(8),
                reader.IsDBNull(9) ? null : reader.GetGuid(9),
                reader.GetFieldValue<DateTimeOffset>(10),
                reader.IsDBNull(11) ? null : reader.GetGuid(11)));
        }

        return rows;
    }

    /// <summary>A user agent no other request in the test sends, to find the rows a request wrote.</summary>
    public static string NewUserAgent() => $"security-log-test/{Guid.CreateVersion7():N}";
}

/// <summary>Sign-in requests sent as they arrive from the internet: through our proxy, from a public client address.</summary>
internal static class SignInRequests
{
    /// <summary>Our proxy's address (a private one, so the API trusts its X-Forwarded-For; ForwardedHeadersSetup).</summary>
    public static readonly IPAddress OurProxy = IPAddress.Parse("10.1.2.3");

    /// <summary>The client our proxy names unless a test says otherwise.</summary>
    public const string Client = "203.0.113.7";

    /// <summary>
    /// POST /api/auth/login. The peer is set explicitly (TestServer's default is none), with X-Forwarded-For when
    /// <paramref name="forwardedFor"/> is given, the User-Agent header as given (none when null), and a bearer token
    /// when <paramref name="accessToken"/> is given.
    /// </summary>
    public static Task<(int Status, string Body)> SignInAsync(
        TestServer server,
        string email,
        string password,
        string? userAgent,
        IPAddress? peer = null,
        string? forwardedFor = Client,
        string? accessToken = null) =>
        SendAsync(server, JsonSerializer.Serialize(new { email, password }, JsonSerializerOptions.Web), userAgent, peer, forwardedFor, accessToken);

    /// <summary>
    /// As <see cref="SignInAsync"/>, with the body exactly as given (malformed JSON, missing fields), sent with
    /// <paramref name="contentType"/> (none when null).
    /// </summary>
    public static Task<(int Status, string Body)> SendAsync(
        TestServer server,
        string json,
        string? userAgent,
        IPAddress? peer = null,
        string? forwardedFor = Client,
        string? accessToken = null,
        string? contentType = Json) =>
        PostAsync(server, "/api/auth/login", json, userAgent, peer, forwardedFor, accessToken, contentType: contentType);

    /// <summary>The content type every request here is sent with unless a test says otherwise.</summary>
    public const string Json = "application/json";

    /// <summary>
    /// A POST to any endpoint, sent as <see cref="SendAsync"/> sends a sign-in, with the refresh cookie when
    /// <paramref name="refreshToken"/> is given, and <paramref name="contentType"/> (none when null).
    /// </summary>
    public static async Task<(int Status, string Body)> PostAsync(
        TestServer server,
        string path,
        string json,
        string? userAgent,
        IPAddress? peer = null,
        string? forwardedFor = Client,
        string? accessToken = null,
        string? refreshToken = null,
        string? contentType = Json)
    {
        var body = Encoding.UTF8.GetBytes(json);
        var context = await server.SendAsync(c =>
        {
            c.Connection.RemoteIpAddress = peer ?? OurProxy;
            c.Request.Method = HttpMethods.Post;
            c.Request.Scheme = "http";
            // A query string, when the path has one, goes where the server reads it, not into the path.
            var query = path.IndexOf('?', StringComparison.Ordinal);
            c.Request.Path = query < 0 ? path : path[..query];
            c.Request.QueryString = query < 0 ? QueryString.Empty : new QueryString(path[query..]);
            if (forwardedFor is not null)
            {
                c.Request.Headers["X-Forwarded-For"] = forwardedFor;
                c.Request.Headers["X-Forwarded-Proto"] = "https";
            }

            if (userAgent is not null)
            {
                c.Request.Headers.UserAgent = userAgent;
            }

            if (accessToken is not null)
            {
                c.Request.Headers.Authorization = $"Bearer {accessToken}";
            }

            if (refreshToken is not null)
            {
                c.Request.Headers.Cookie = $"{Auth.RefreshCookie.Name}={refreshToken}";
            }

            if (contentType is not null)
            {
                c.Request.ContentType = contentType;
            }
            c.Request.Body = new MemoryStream(body);
        });

        using var reader = new StreamReader(context.Response.Body, Encoding.UTF8);
        return (context.Response.StatusCode, await reader.ReadToEndAsync());
    }
}
