using FleetCheck.Application.Auth;
using FleetCheck.Application.Common;
using FleetCheck.Application.Demo;
using FleetCheck.Application.Drivers;
using FleetCheck.Application.Files;
using FleetCheck.Application.Roles;
using FleetCheck.Application.Users;
using FleetCheck.Application.Vehicles;
using FleetCheck.Domain.Drivers;
using FleetCheck.Domain.Users;
using FleetCheck.Domain.Vehicles;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace FleetCheck.Api;

/// <summary>
/// Maps typed business exceptions to problem details with their status code, in one place
/// (docs/backend.md). Any other exception is left to the default handler: 500, logged, no details.
/// </summary>
internal sealed class ProblemExceptionHandler(IProblemDetailsService problemDetails, ProblemDetailsFactory factory) : IExceptionHandler
{
    /// <summary>A refusal the screens tell apart: the record changed since it was read (specs/backend-architecture.md).</summary>
    public const string RowChangedType = "urn:fleetcheck:problem:row-changed";

    /// <summary>Sign-in refused because the organisation is suspended or cancelled (specs/auth.md, FR-A1).</summary>
    public const string OrganisationSuspendedType = "urn:fleetcheck:problem:organisation-suspended";

    /// <summary>The account must change its temporary password first (specs/auth.md, FR-A1).</summary>
    public const string PasswordChangeRequiredType = "urn:fleetcheck:problem:password-change-required";

    /// <summary>The change would leave the organisation without an active Org Admin (specs/users.md).</summary>
    public const string LastOrgAdminType = "urn:fleetcheck:problem:last-org-admin";

    /// <summary>An Org Admin disabling themselves or resetting their own password (specs/users.md).</summary>
    public const string SelfChangeType = "urn:fleetcheck:problem:self-change";

    /// <summary>Disabling a role an active user holds (specs/roles-and-permissions.md, 3.5).</summary>
    public const string RoleInUseType = "urn:fleetcheck:problem:role-in-use";

    /// <summary>Disabling the Organisation Admin role.</summary>
    public const string ProtectedRoleType = "urn:fleetcheck:problem:protected-role";

    /// <summary>Assigning a vehicle to a driver who already has it (specs/vehicles.md, FR-V4).</summary>
    public const string AlreadyAssignedType = "urn:fleetcheck:problem:already-assigned";

    /// <summary>No place to keep files is set (specs/maintenance-and-usage.md, "Vehicle log", task 3).</summary>
    public const string FilesDisabledType = "urn:fleetcheck:problem:files-disabled";

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var problem = exception switch
        {
            // SPEC 7.1 rule 7: the same 404 for a missing record and another organisation's record.
            NotFoundException notFound => new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "Not found",
                Detail = notFound.Message,
            },

            // The record changed since the caller read it (docs/backend.md, concurrency conflict).
            ConflictException conflict => new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Conflict",
                Type = RowChangedType,
                Detail = conflict.Message,
            },

            // Outside demo mode the demo endpoints do not exist.
            DemoModeOffException => new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "Not found",
            },

            // Where no files are kept, their endpoints do not exist either.
            FilesDisabledException disabled => new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "Not found",
                Type = FilesDisabledType,
                Detail = disabled.Message,
            },

            // FR-A4: a shared account may not change its password or delete organisations or users, and only the
            // Super Admin may change a shared account. The caller is allowed in general, so 403 with the rule's own
            // message, not a validation error.
            DemoAccountRestrictedException restricted => new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden,
                Title = "Forbidden",
                Detail = restricted.Message,
            },

            // Allowed by the permission, but not here: a platform user on an organisation's own data.
            ForbiddenException forbidden => new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden,
                Title = "Forbidden",
                Detail = forbidden.Message,
            },

            // The right password, but the organisation is suspended or cancelled: its own type, for the sign-in page.
            OrganisationSuspendedException suspended => new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden,
                Title = "Forbidden",
                Type = OrganisationSuspendedType,
                Detail = suspended.Message,
            },

            // Disabling the last active Org Admin, or removing their role: its own type, for the users page.
            LastOrgAdminException last => new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Conflict",
                Type = LastOrgAdminType,
                Detail = last.Message,
            },

            // Disabling a role someone active holds: its own type, for the roles page.
            RoleInUseException inUse => new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Conflict",
                Type = RoleInUseType,
                Detail = inUse.Message,
            },

            // A second open assignment of the same driver and vehicle: its own type, for the assign forms.
            AlreadyAssignedException assigned => new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Conflict",
                Type = AlreadyAssignedType,
                Detail = assigned.Message,
            },

            // Disabling the Organisation Admin role: no field to name, so its own type.
            ProtectedRoleException isProtected => new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Bad request",
                Type = ProtectedRoleType,
                Detail = isProtected.Message,
            },

            // An Org Admin disabling themselves or resetting their own password: no field to name, so its own type.
            SelfChangeException self => new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Bad request",
                Type = SelfChangeType,
                Detail = self.Message,
            },

            // Signed in with a temporary password: its own type, so a client can tell this refusal from a missing permission.
            PasswordChangeRequiredException required => new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden,
                Title = "Forbidden",
                Type = PasswordChangeRequiredType,
                Detail = required.Message,
            },

            // One message whatever went wrong (unknown email, wrong password, disabled account), so the
            // response does not say which (Application/Auth/AuthenticationFailedException).
            AuthenticationFailedException failed => new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Unauthorized",
                Detail = failed.Message,
            },
            // A field the validator passed but the handler found wrong (a wrong current password, FR-A3): the
            // same 400 shape as a validator failure, naming the field. Built by the factory, so the key is published
            // as every other error key is (PublishedErrorKeys).
            FieldInvalidException invalid => FieldProblem(httpContext, invalid),

            // Domain rules on one request field (specs/vehicles.md, Demo v1, part 2): the same 400 shape, naming it.
            ReturnToServiceBlockedException blocked =>
                FieldProblem(httpContext, new FieldInvalidException(nameof(ChangeVehicleStatusRequest.OperationalStatus), blocked.Message)),
            OdometerReadingTooLowException tooLow =>
                FieldProblem(httpContext, new FieldInvalidException(nameof(AddOdometerReadingRequest.ReadingKm), tooLow.Message)),
            AssignmentDateException date => FieldProblem(httpContext, new FieldInvalidException(
                date.IsStart ? nameof(AssignVehicleRequest.StartDate) : nameof(EndAssignmentRequest.EndDate), date.Message)),
            _ => null,
        };

        if (problem is null)
        {
            return false;
        }

        httpContext.Response.StatusCode = problem.Status ?? StatusCodes.Status500InternalServerError;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception,
        });
    }

    private ValidationProblemDetails FieldProblem(HttpContext httpContext, FieldInvalidException invalid)
    {
        var errors = new ModelStateDictionary();
        errors.AddModelError(invalid.Field, invalid.Message);
        return factory.CreateValidationProblemDetails(httpContext, errors, StatusCodes.Status400BadRequest);
    }
}
