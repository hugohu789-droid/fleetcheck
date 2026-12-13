using FleetCheck.Application.Authorization;
using FleetCheck.Application.Vehicles;
using FleetCheck.Domain.Authorization;
using FleetCheck.Domain.Users;
using FluentValidation;

namespace FleetCheck.Application.Roles;

/// <summary>The fields set on a role or a template.</summary>
public interface IRoleFields
{
    /// <summary>Trimmed; 1 to 50 characters; unique in the organisation without case.</summary>
    string? Name { get; }

    /// <summary><c>all</c>, or <c>assigned</c> for only the vehicles assigned to the user's driver; required.</summary>
    string? VehicleScope { get; }

    /// <summary>At least one organisation permission code; each with the view permission it needs.</summary>
    IReadOnlyList<string>? Permissions { get; }

    /// <summary>Always refused: the system sets a role's code, so an organisation's role can never pass for a template's copy.</summary>
    string? Code { get; }
}

/// <summary>The body of <c>POST /api/roles</c>.</summary>
/// <param name="Code">Must be left out: the system sets the code.</param>
public sealed record CreateRoleRequest(string? Name, string? VehicleScope, IReadOnlyList<string>? Permissions, string? Code = null) : IRoleFields;

/// <summary>The body of <c>PUT /api/roles/{id}</c> and of <c>PUT /api/platform/role-templates/{id}</c>.</summary>
/// <param name="RowVersion">The version the caller read; required.</param>
/// <param name="Code">Must be left out: a code never changes.</param>
public sealed record UpdateRoleRequest(
    string? Name, string? VehicleScope, IReadOnlyList<string>? Permissions, uint? RowVersion, string? Code = null) : IRoleFields;

/// <summary>The body of disable and enable: the row version the caller read.</summary>
public sealed record RoleVersionRequest(uint? RowVersion);

/// <summary>What can be checked without knowing which role it is; <see cref="RolePermissionRules.Problem"/> has the rest.</summary>
internal static class RoleFieldRules
{
    public static void Apply<T>(AbstractValidator<T> validator)
        where T : IRoleFields
    {
        validator.RuleFor(r => r.Name)
            .NotEmpty()
            .Must(name => name is null || name.Trim().Length <= RoleFields.NameMaxLength)
            .WithMessage($"A name can have at most {RoleFields.NameMaxLength} characters.")
            .Must(name => name is null || UserFields.IsPlainText(name.Trim()))
            .WithMessage(UserFields.PlainTextMessage);
        validator.RuleFor(r => r.Code)
            .Null()
            .WithMessage("The system sets a role's code.");
        validator.RuleFor(r => r.VehicleScope)
            .Must(scope => ApiCodes.Parse<VehicleScope>(scope) is not null)
            .WithMessage($"Choose {ApiCodes.Of(VehicleScope.All)} or {ApiCodes.Of(VehicleScope.Assigned)}.");
        validator.RuleFor(r => r.Permissions)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithMessage("Give the role at least one permission.")
            .Must(codes => codes!.All(RolePermissionRules.IsOrganisationPermission)) // NotEmpty, above.
            .WithMessage("Only an organisation's permissions can be given.")
            .Must(codes => RolePermissionRules.MissingView(codes!) is null) // As above.
            .WithMessage((_, codes) => $"These permissions also need {RolePermissionRules.MissingView(codes!)}."); // As above.
    }
}

public sealed class CreateRoleRequestValidator : AbstractValidator<CreateRoleRequest>
{
    public CreateRoleRequestValidator() => RoleFieldRules.Apply(this);
}

public sealed class UpdateRoleRequestValidator : AbstractValidator<UpdateRoleRequest>
{
    public UpdateRoleRequestValidator()
    {
        RoleFieldRules.Apply(this);

        // A missing version is refused, not taken as 0.
        RuleFor(r => r.RowVersion).NotNull();
    }
}

public sealed class RoleVersionRequestValidator : AbstractValidator<RoleVersionRequest>
{
    public RoleVersionRequestValidator() => RuleFor(r => r.RowVersion).NotNull();
}
