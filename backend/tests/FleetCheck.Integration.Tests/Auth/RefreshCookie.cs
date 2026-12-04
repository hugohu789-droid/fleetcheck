using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using FleetCheck.Application.Auth;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Net.Http.Headers;

namespace FleetCheck.Integration.Tests.Auth;

/// <summary>
/// The refresh-token cookie as the browser handles it (SPEC 6.3). The tests read Set-Cookie and send the
/// Cookie header themselves, so each request carries exactly the token the test chose.
/// </summary>
internal static class RefreshCookie
{
    public const string Name = "__Secure-fleetcheck-refresh";

    /// <summary>
    /// Client options without the test client's own cookie jar. With a jar, a cookie that lost its Secure
    /// flag would be stored and sent back as well, so a test meant to send an old token would send the
    /// newest one too and pass for the wrong reason.
    /// </summary>
    public static WebApplicationFactoryClientOptions NoCookieJar => new() { HandleCookies = false };

    private static readonly Uri _login = new("/api/auth/login", UriKind.Relative);
    private static readonly Uri _refresh = new("/api/auth/refresh", UriKind.Relative);
    private static readonly Uri _logout = new("/api/auth/logout", UriKind.Relative);

    /// <summary>The refresh cookie the response sets, or null when it sets none.</summary>
    public static SetCookieHeaderValue? From(HttpResponseMessage response) =>
        response.Headers.TryGetValues(HeaderNames.SetCookie, out var values)
            ? SetCookieHeaderValue.ParseList([.. values]).SingleOrDefault(c => c.Name == Name)
            : null;

    /// <summary>Signs in and returns the access token and the refresh token from the cookie.</summary>
    public static async Task<Session> SignInAsync(HttpClient client, TestAccount account)
    {
        using var response = await client.PostAsJsonAsync(_login, new { email = account.Email, password = AuthTestData.Password });
        response.EnsureSuccessStatusCode();
        return await SessionFromAsync(response);
    }

    /// <summary>POST /api/auth/refresh with the given refresh token in the cookie (none when null).</summary>
    public static async Task<HttpResponseMessage> RefreshAsync(HttpClient client, string? refreshToken, string? accessToken = null, Uri? uri = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, uri ?? _refresh);
        return await SendAsync(client, request, refreshToken, accessToken);
    }

    /// <summary>POST /api/auth/logout with the access token and the refresh cookie.</summary>
    public static async Task<HttpResponseMessage> LogoutAsync(HttpClient client, string? accessToken, string? refreshToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, _logout);
        return await SendAsync(client, request, refreshToken, accessToken);
    }

    public static async Task<Session> SessionFromAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadFromJsonAsync<AccessTokenResponse>() ?? throw new InvalidOperationException("No access token.");
        var cookie = From(response) ?? throw new InvalidOperationException("No refresh cookie.");
        return new Session(body.AccessToken, cookie.Value.ToString());
    }

    /// <summary>What the database stores for a token: SHA-256, base64url (docs: only a hash is stored).</summary>
    public static string Hash(string refreshToken) =>
        Convert.ToBase64String(SHA256.HashData(Encoding.ASCII.GetBytes(refreshToken))).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, HttpRequestMessage request, string? refreshToken, string? accessToken)
    {
        if (refreshToken is not null)
        {
            request.Headers.Add(HeaderNames.Cookie, $"{Name}={refreshToken}");
        }

        if (accessToken is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        }

        return await client.SendAsync(request);
    }
}

internal sealed record Session(string AccessToken, string RefreshToken);
