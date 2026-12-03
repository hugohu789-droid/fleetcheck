using FleetCheck.Application.Health;
using FleetCheck.Infrastructure.Health;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FleetCheck.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Registers Infrastructure services. Called only from Api's Program.cs.</summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        // "Name=" makes EF Core read ConnectionStrings:Default from configuration when the context
        // is first used, so the connection string comes from environment or secrets, never from code.
        services.AddDbContext<FleetCheckDbContext>(options => options.UseNpgsql("Name=ConnectionStrings:Default"));
        services.AddScoped<IDatabaseStatus, DatabaseStatus>();
        return services;
    }
}
