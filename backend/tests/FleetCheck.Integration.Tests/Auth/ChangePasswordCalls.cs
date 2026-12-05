using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Net.Http.Headers;
using Npgsql;

namespace FleetCheck.Integration.Tests.Auth;

/// <summary>Calls to <c>POST /api/auth/change-password</c> (FR-A3) and what the tests check around them.</summary>
internal static class ChangePasswordCalls
{
    public const string NewPassword = "Another-test-password-2";

    private static readonly Uri _changePassword = new("/api/auth/change-password", UriKind.Relative);
    private static readonly Uri _login = new("/api/auth/login", UriKind.Relative);

    /// <summary>The answer: status, the names of the fields in a 400's errors (empty otherwise), and the body.</summary>
    public sealed record Answer(HttpStatusCode Status, IReadOnlyList<string> Fields, string Body, string? ContentType, string? RetryAfter);

    /// <summary>Sends the body as JSON with the access token and, when given, the refresh cookie and a query string.</summary>
    public static async Task<Answer> ChangeAsync(HttpClient client, string? accessToken, object body, string? refreshToken = null, string? query = null, CancellationToken cancellationToken = default)
    {
        var uri = query is null ? _changePassword : new Uri($"{_changePassword}?{query}", UriKind.Relative);
        using var request = new HttpRequestMessage(HttpMethod.Post, uri) { Content = JsonContent.Create(body) };
        if (accessToken is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        }

        if (refreshToken is not null)
        {
            request.Headers.Add(HeaderNames.Cookie, $"{RefreshCookie.Name}={refreshToken}");
        }

        using var response = await client.SendAsync(request, cancellationToken);
        var text = await response.Content.ReadAsStringAsync(cancellationToken);
        var fields = response.StatusCode == HttpStatusCode.BadRequest ? ErrorFields(text) : [];
        var retryAfter = response.Headers.TryGetValues(HeaderNames.RetryAfter, out var values) ? values.Single() : null;
        return new Answer(response.StatusCode, fields, text, response.Content.Headers.ContentType?.MediaType, retryAfter);
    }

    /// <summary>The usual request: the test accounts' password as the current one, <see cref="NewPassword"/> as the new.</summary>
    public static object Body(string currentPassword = AuthTestData.Password, string newPassword = NewPassword) =>
        new { currentPassword, newPassword };

    /// <summary>The status of a sign-in with this email and password.</summary>
    public static async Task<HttpStatusCode> SignInStatusAsync(HttpClient client, TestAccount account, string password)
    {
        using var response = await client.PostAsJsonAsync(_login, new { email = account.Email, password });
        return response.StatusCode;
    }

    /// <summary>The status of a refresh with this refresh token.</summary>
    public static async Task<HttpStatusCode> RefreshStatusAsync(HttpClient client, string refreshToken)
    {
        using var response = await RefreshCookie.RefreshAsync(client, refreshToken);
        return response.StatusCode;
    }

    /// <summary>How many of the account's refresh tokens are not revoked, read from the table.</summary>
    public static async Task<int> UnrevokedTokensAsync(string connectionString, TestAccount account)
    {
        var (table, column) = account.TenantId is null ? ("platform_refresh_token", "platform_user_id") : ("refresh_token", "app_user_id");
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"SELECT count(*) FROM {table} WHERE {column} = @user AND revoked_at IS NULL", connection);
        command.Parameters.AddWithValue("user", account.Id);
        return Convert.ToInt32(await command.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>Runs an UPDATE on refresh_token rows matched by the token's hash, as an older row or another request would leave them.</summary>
    public static async Task UpdateTokenAsync(string connectionString, string refreshToken, string set, string parameter, object value)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"UPDATE refresh_token SET {set} WHERE token_hash = @hash", connection);
        command.Parameters.AddWithValue("hash", RefreshCookie.Hash(refreshToken));
        command.Parameters.AddWithValue(parameter, value);
        if (await command.ExecuteNonQueryAsync() != 1)
        {
            throw new InvalidOperationException("No refresh token row with that hash.");
        }
    }

    private static List<string> ErrorFields(string body)
    {
        using var json = JsonDocument.Parse(body);
        return [.. json.RootElement.GetProperty("errors").EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal)];
    }
}
