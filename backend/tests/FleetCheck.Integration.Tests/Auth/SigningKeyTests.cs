using System.Diagnostics;
using System.Net;
using FleetCheck.Application.Auth;
using Microsoft.Extensions.DependencyInjection;

namespace FleetCheck.Integration.Tests.Auth;

/// <summary>
/// The access token signing key (Jwt:SigningKey, from the JWT_SIGNING_KEY secret in production). Outside
/// Development the API does not start without a usable key, rather than failing at the first sign-in.
/// In Development with no key it makes a random one for the life of the process, so no key needs to be
/// written in any file.
/// </summary>
public class SigningKeyTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    // Start-up validation runs before any database access.
    private const string _noDatabase = "Host=127.0.0.1;Port=1;Database=none;Username=none;Password=none";

    public static TheoryData<string?> UnusableKeys => new()
    {
        null,
        "",
        "not base64 at all!",
        // 31 different bytes: one short of the 256 bits HS256 needs.
        Convert.ToBase64String([.. Enumerable.Range(1, 31).Select(i => (byte)i)]),
        // Long enough, but one byte repeated: a placeholder, not a secret.
        Convert.ToBase64String(new byte[32]),
        Convert.ToBase64String(Enumerable.Repeat((byte)0xFF, 48).ToArray()),
    };

    [Theory]
    [MemberData(nameof(UnusableKeys))]
    public async Task OutsideDevelopmentTheApiDoesNotStartWithoutAUsableKey(string? key)
    {
        // The real API process, not WebApplicationFactory: when the host fails to start, the factory can reach
        // the app's service provider after the app has disposed it, and then reports ObjectDisposedException
        // instead of the start-up error (seen under load). A process shows exactly what a deploy would see.
        var (exitCode, output) = await RunApiAsync(key);

        Assert.NotEqual(0, exitCode);
        // The whole output in the failure message: Assert.Contains would cut it to a few dozen characters.
        Assert.True(output.Contains("Jwt:SigningKey", StringComparison.Ordinal), output);
    }

    /// <summary>Starts the built API (FleetCheck.Api.dll, copied next to the tests) in Production with this key,
    /// and waits for it to exit. A process that did not exit within a minute did not refuse the key, which these
    /// tests count as a failure: it is stopped and reported.</summary>
    private static async Task<(int ExitCode, string Output)> RunApiAsync(string? key)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = AppContext.BaseDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "FleetCheck.Api.dll"));
        // Nothing from the machine running the tests decides the environment or the key.
        foreach (var name in new[] { "ASPNETCORE_ENVIRONMENT", "DOTNET_ENVIRONMENT", "Jwt__SigningKey" })
        {
            start.Environment.Remove(name);
        }

        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Production";
        start.Environment["ASPNETCORE_URLS"] = "http://127.0.0.1:0";
        start.Environment["ConnectionStrings__Default"] = _noDatabase;
        if (key is not null)
        {
            start.Environment["Jwt__SigningKey"] = key;
        }

        using var process = Process.Start(start) ?? throw new InvalidOperationException("The API process did not start.");
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(1));
        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync();
            return (0, "The API was still running after a minute, so it started. Output:\n" + await stdout + await stderr);
        }

        return (process.ExitCode, await stdout + await stderr);
    }

    [Fact]
    public void OutsideDevelopmentAUsableKeyStartsTheApi()
    {
        using var factory = new ApiFactory(_noDatabase, environment: "Production");

        using var client = factory.CreateClient();
    }

    [Fact]
    public async Task InDevelopmentWithoutAKeyTheApiIssuesAndAcceptsItsOwnTokens()
    {
        await using var factory = new ApiFactory(postgres.ConnectionString, signingKey: null, environment: "Development");
        using var client = factory.CreateClient();
        var data = await AuthTestData.CreateAsync(factory, postgres.ConnectionString);

        var token = await AuthTestData.SignInAsync(client, data.OrgAdminA);
        using var response = await AuthTestData.GetMeAsync(client, token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task InDevelopmentWithoutAKeyATokenSignedWithTheTestKeyIsRefused()
    {
        // The random key really is used: a token signed with any other key, here the tests' one, fails.
        await using var withTestKey = new ApiFactory(postgres.ConnectionString);
        var data = await AuthTestData.CreateAsync(withTestKey, postgres.ConnectionString);
        var token = withTestKey.Services.GetRequiredService<IAccessTokenIssuer>().Issue(data.OrgAdminA.Id, data.TenantA, []).AccessToken;

        await using var withoutKey = new ApiFactory(postgres.ConnectionString, signingKey: null, environment: "Development");
        using var client = withoutKey.CreateClient();
        using var response = await AuthTestData.GetMeAsync(client, token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
