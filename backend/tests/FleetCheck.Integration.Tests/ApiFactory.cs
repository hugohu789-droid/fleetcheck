using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FleetCheck.Integration.Tests;

/// <summary>Runs the real API in memory against the given database.</summary>
/// <param name="configureServices">Optional test replacements, e.g. a fake TimeProvider.</param>
internal sealed class ApiFactory(string connectionString, Action<IServiceCollection>? configureServices = null)
    : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Default", connectionString);
        if (configureServices is not null)
        {
            builder.ConfigureTestServices(configureServices);
        }
    }
}
