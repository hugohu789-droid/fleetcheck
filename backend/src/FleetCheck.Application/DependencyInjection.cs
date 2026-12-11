using FleetCheck.Application.Users;
using FleetCheck.Application.Vehicles;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace FleetCheck.Application;

public static class DependencyInjection
{
    /// <summary>Registers Application services. Called only from Api's Program.cs.</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // Every request validator in this project (docs/backend.md, Validation).
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, ServiceLifetime.Singleton);
        services.AddScoped<ListUsers>();
        services.AddScoped<GetUser>();
        services.AddScoped<UpdateUser>();
        services.AddScoped<ListVehicles>();
        services.AddScoped<GetVehicle>();
        services.AddScoped<CreateVehicle>();
        services.AddScoped<UpdateVehicle>();
        services.AddScoped<ChangeVehicleStatus>();
        services.AddScoped<AddComplianceRecord>();
        services.AddScoped<AddOdometerReading>();
        return services;
    }
}
