using FleetCheck.Application.Auth;
using FleetCheck.Application.Common;
using FleetCheck.Application.Compliance;
using FleetCheck.Application.Dashboard;
using FleetCheck.Application.Demo;
using FleetCheck.Application.Drivers;
using FleetCheck.Application.Files;
using FleetCheck.Application.Health;
using FleetCheck.Application.LogEntries;
using FleetCheck.Application.Logs;
using FleetCheck.Application.Organisations;
using FleetCheck.Application.Roles;
using FleetCheck.Application.Todos;
using FleetCheck.Application.Users;
using FleetCheck.Application.Vehicles;
using FleetCheck.Infrastructure.Auth;
using FleetCheck.Infrastructure.Compliance;
using FleetCheck.Infrastructure.Dashboard;
using FleetCheck.Infrastructure.Demo;
using FleetCheck.Infrastructure.Drivers;
using FleetCheck.Infrastructure.Files;
using FleetCheck.Infrastructure.Health;
using FleetCheck.Infrastructure.LogEntries;
using FleetCheck.Infrastructure.Logs;
using FleetCheck.Infrastructure.Organisations;
using FleetCheck.Infrastructure.Persistence;
using FleetCheck.Infrastructure.Roles;
using FleetCheck.Infrastructure.Time;
using FleetCheck.Infrastructure.Todos;
using FleetCheck.Infrastructure.Users;
using FleetCheck.Infrastructure.Vehicles;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FleetCheck.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Registers Infrastructure services. Called only from Api's Program.cs.</summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<AuditLogInterceptor>();
        services.AddScoped<AuditColumnsInterceptor>();
        services.AddScoped<TenantOwnershipInterceptor>();
        services.AddScoped<DemoDeleteInterceptor>();
        services.AddScoped<LogAppendOnlyInterceptor>();

        // The connection string is read from configuration (environment variable or Container Apps
        // secret), never from code. It is read when a context is created, not at registration, and
        // may be a postgresql:// URL as Neon gives it out.
        services.AddDbContext<FleetCheckDbContext>((provider, options) =>
        {
            var connectionString = provider.GetRequiredService<IConfiguration>().GetConnectionString("Default");

            // With no connection string the context is still created, so design-time commands
            // (dotnet ef migrations add) work without a database; any real query then fails, and the
            // health check reports the database as down.
            var npgsql = string.IsNullOrWhiteSpace(connectionString)
                ? options.UseNpgsql()
                : options.UseNpgsql(PostgresConnectionString.ToNpgsql(connectionString));

            npgsql.UseSnakeCaseNamingConvention()
                .AddInterceptors(
                    // First, so the audit rows it adds pass through the others like any row (their tenant, their
                    // audit columns). It reads the values to record before the others run, so the others must
                    // change only fields the audit leaves out (AuditLogInterceptor, remarks); a test pins the order.
                    provider.GetRequiredService<AuditLogInterceptor>(),
                    provider.GetRequiredService<TenantOwnershipInterceptor>(),
                    provider.GetRequiredService<DemoDeleteInterceptor>(),
                    provider.GetRequiredService<LogAppendOnlyInterceptor>(),
                    provider.GetRequiredService<AuditColumnsInterceptor>());
        });
        services.AddScoped<IPlatformQuery, PlatformQuery>();
        services.AddScoped<IDatabaseStatus, DatabaseStatus>();
        services.AddScoped<SignInLookup>();
        services.AddScoped<IUserAccounts, UserAccounts>();
        services.AddScoped<IUsers, UserQueries>();
        services.AddScoped<IUserUpdates, UserUpdates>();
        services.AddScoped<IRoles, RoleQueries>();
        services.AddScoped<IRoleUpdates, RoleUpdates>();
        services.AddScoped<IRoleTemplates, RoleTemplates>();
        services.AddScoped<IOrganisations, OrganisationQueries>();
        services.AddScoped<IOrganisationUpdates, OrganisationUpdates>();
        services.AddScoped<VisibleVehicles>();
        services.AddScoped<IVehicles, VehicleQueries>();
        services.AddScoped<IDrivers, DriverQueries>();
        services.AddScoped<IDriverUpdates, DriverUpdates>();
        services.AddScoped<ILogEntries, LogEntryQueries>();
        services.AddScoped<ILogEntryUpdates, LogEntryUpdates>();
        services.AddSingleton<IFileStore, FolderFileStore>();
        services.AddScoped<IFiles, FileRows>();
        services.AddScoped<IDashboard, DashboardQueries>();
        services.AddScoped<ITodos, TodoQueries>();
        services.AddScoped<IVehicleUpdates, VehicleUpdates>();
        services.AddSingleton<IBusinessDate, BusinessDate>();
        services.AddScoped<ComplianceRecalculation>();
        services.AddScoped<IComplianceRecalculation>(provider => provider.GetRequiredService<ComplianceRecalculation>());
        services.AddScoped<IRefreshTokens, RefreshTokens>();
        services.AddScoped<IPasswordChanges, PasswordChanges>();
        services.AddScoped<IRefreshTokenCleanup, RefreshTokenCleanup>();
        services.AddScoped<IDemoSeeder, DemoSeeder>();
        services.AddScoped<IFleetAdminCreator, FleetAdminCreator>();
        services.AddScoped<IDemoSuperAdminRetirement, DemoSuperAdminRetirement>();
        services.AddScoped<ISecurityLog, SecurityLog>();
        return services;
    }
}
