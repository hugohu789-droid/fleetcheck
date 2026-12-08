using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FleetCheck.Integration.Tests;

/// <summary>Runs the real API in memory against the given database.</summary>
/// <param name="configureServices">Optional test replacements, e.g. a fake TimeProvider.</param>
/// <param name="signingKey">The access token signing key (Jwt:SigningKey); <see cref="TestSigningKey"/> unless a test needs another or none.</param>
/// <param name="environment">The host environment; WebApplicationFactory's default is Development.</param>
/// <param name="jobsEnabled">Whether background jobs run (Jobs:Enabled). Off unless a test is about a job, so a job cannot change a test's rows underneath it.</param>
/// <param name="demoEnabled">Demo mode (Demo:Enabled). Off unless a test is about the demo data, so other tests' databases hold only their own rows; null leaves the setting to appsettings.json.</param>
/// <param name="settings">Further settings by configuration key, such as <c>FleetAdmin:Email</c>.</param>
internal sealed class ApiFactory(
    string connectionString,
    Action<IServiceCollection>? configureServices = null,
    string? signingKey = ApiFactory.TestSigningKey,
    string? environment = null,
    bool jobsEnabled = false,
    bool? demoEnabled = false,
    IReadOnlyDictionary<string, string>? settings = null)
    : WebApplicationFactory<Program>
{
    /// <summary>
    /// A fixed key for tests only, so a test can build its own tokens (Auth/AccessTokenTests). Base64 of
    /// "integration-tests-only-signing-key-0123456789-0123456789-abcdefghij" (67 bytes, long enough to forge an HS512 token in tests); never used outside tests.
    /// </summary>
    public const string TestSigningKey = "aW50ZWdyYXRpb24tdGVzdHMtb25seS1zaWduaW5nLWtleS0wMTIzNDU2Nzg5LTAxMjM0NTY3ODktYWJjZGVmZ2hpag==";

    public static byte[] TestSigningKeyBytes => Convert.FromBase64String(TestSigningKey);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Default", connectionString);
        builder.UseSetting("Jobs:Enabled", jobsEnabled ? "true" : "false");
        if (demoEnabled is not null)
        {
            builder.UseSetting("Demo:Enabled", demoEnabled.Value ? "true" : "false");
        }
        if (signingKey is not null)
        {
            builder.UseSetting("Jwt:SigningKey", signingKey);
        }

        foreach (var (key, value) in settings ?? new Dictionary<string, string>())
        {
            builder.UseSetting(key, value);
        }

        if (environment is not null)
        {
            builder.UseEnvironment(environment);
        }

        if (configureServices is not null)
        {
            builder.ConfigureTestServices(configureServices);
        }
    }
}
