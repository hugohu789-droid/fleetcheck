using FleetCheck.Application.Dashboard;
using FleetCheck.Application.Drivers;
using FleetCheck.Application.Files;
using FleetCheck.Application.LogEntries;
using FleetCheck.Application.Organisations;
using FleetCheck.Application.Roles;
using FleetCheck.Application.Todos;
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
        services.AddScoped<UserActor>();
        services.AddScoped<CreateUser>();
        services.AddScoped<DisableUser>();
        services.AddScoped<EnableUser>();
        services.AddScoped<ResetUserPassword>();
        services.AddScoped<ListRoles>();
        services.AddScoped<GetRole>();
        services.AddScoped<CreateRole>();
        services.AddScoped<UpdateRole>();
        services.AddScoped<DisableRole>();
        services.AddScoped<EnableRole>();
        services.AddScoped<ManageRoleTemplates>();
        services.AddScoped<ListOrganisations>();
        services.AddScoped<GetOrganisation>();
        services.AddScoped<CreateOrganisation>();
        services.AddScoped<UpdateOrganisation>();
        services.AddScoped<ChangeOrganisationStatus>();
        services.AddScoped<OrganisationScope>();
        services.AddScoped<ListOrganisationUsers>();
        services.AddScoped<GetOrganisationUser>();
        services.AddScoped<AddOrganisationAdmin>();
        services.AddScoped<DisableOrganisationUser>();
        services.AddScoped<EnableOrganisationUser>();
        services.AddScoped<ResetOrganisationUserPassword>();
        services.AddScoped<AddFile>();
        services.AddScoped<OpenFile>();
        services.AddScoped<RemoveFile>();
        services.AddScoped<ListVehicles>();
        services.AddScoped<GetVehicle>();
        services.AddScoped<CreateVehicle>();
        services.AddScoped<UpdateVehicle>();
        services.AddScoped<ChangeVehicleStatus>();
        services.AddScoped<AddComplianceRecord>();
        services.AddScoped<AddRecordCost>();
        services.AddScoped<AddOdometerReading>();
        services.AddScoped<ListDrivers>();
        services.AddScoped<GetDriver>();
        services.AddScoped<CreateDriver>();
        services.AddScoped<UpdateDriver>();
        services.AddScoped<ArchiveDriver>();
        services.AddScoped<RestoreDriver>();
        services.AddScoped<LinkDriver>();
        services.AddScoped<SetDriverLicence>();
        services.AddScoped<MyLicence>();
        services.AddScoped<ListVehicleAssignments>();
        services.AddScoped<AssignVehicle>();
        services.AddScoped<EndAssignment>();
        services.AddScoped<ReturnVehicle>();
        services.AddScoped<ListLogEntries>();
        services.AddScoped<CreateLogEntry>();
        services.AddScoped<UpdateLogEntry>();
        services.AddScoped<RemoveLogEntry>();
        services.AddScoped<GetDashboard>();
        services.AddScoped<ListTodos>();
        services.AddScoped<CloseTodo>();
        return services;
    }
}
