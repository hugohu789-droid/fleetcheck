using FleetCheck.Application.Health;
using FleetCheck.Infrastructure.Health;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FleetCheck.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Registers Infrastructure services. Called only from Api's Program.cs.</summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        // The connection string is read from configuration (environment variable or Container Apps
        // secret), never from code. It is read when a context is created, not at registration, and
        // may be a postgresql:// URL as Neon gives it out.
        services.AddDbContext<FleetCheckDbContext>((provider, options) => options.UseNpgsql(
            PostgresConnectionString.ToNpgsql(provider.GetRequiredService<IConfiguration>().GetConnectionString("Default"))));
        services.AddScoped<IDatabaseStatus, DatabaseStatus>();
        return services;
    }
}
