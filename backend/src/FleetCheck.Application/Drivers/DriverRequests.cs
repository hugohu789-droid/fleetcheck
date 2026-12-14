using FleetCheck.Application.Vehicles;
using FleetCheck.Domain.Drivers;
using FleetCheck.Domain.Users;
using FleetCheck.Domain.Vehicles;
using FluentValidation;

namespace FleetCheck.Application.Drivers;

/// <summary>The query of <c>GET /api/drivers</c>.</summary>
public sealed record ListDriversRequest
{
    public const int MaxPageSize = 100;

    /// <summary>The page number, from 1.</summary>
    public int Page { get; init; } = 1;

    /// <summary>Drivers per page, 1 to 100.</summary>
    public int PageSize { get; init; } = 20;

    /// <summary>Part of the name, any case.</summary>
    public string? Search { get; init; }

    /// <summary><c>active</c> (default) or <c>archived</c>.</summary>
    public string Status { get; init; } = "active";

    /// <summary>
    /// <c>none</c>, <c>ok</c>, <c>renewable</c>, <c>due_soon</c> or <c>overdue</c>; all when left out. Finds only drivers whose
    /// licence the caller may see.
    /// </summary>
    public string? LicenceStatus { get; init; }

    /// <summary><c>name</c> or <c>licenceExpiresOn</c> (no date last), each with a leading <c>-</c> for descending.</summary>
    public string Sort { get; init; } = "name";
}

/// <summary>The body of <c>POST /api/drivers</c>.</summary>
public sealed record CreateDriverRequest(string? Name);

/// <summary>The body of <c>PUT /api/drivers/{id}</c>.</summary>
/// <param name="RowVersion">The version the caller read; required.</param>
public sealed record UpdateDriverRequest(string? Name, uint? RowVersion);

/// <summary>The body of archive and restore: the version the caller read.</summary>
public sealed record DriverVersionRequest(uint? RowVersion);

/// <summary>The body of <c>PUT /api/drivers/{id}/user</c>.</summary>
/// <param name="UserId">A user of the organisation, or null to unlink.</param>
public sealed record LinkDriverRequest(Guid? UserId, uint? RowVersion);

/// <summary>The body of <c>PUT /api/drivers/{id}/licence</c> and <c>PUT /api/auth/me/licence</c>.</summary>
/// <param name="ExpiresOn">The day the licence expires, also one in the past; null clears it.</param>
/// <param name="RowVersion">The driver's version the caller read; required.</param>
public sealed record SetLicenceRequest(DateOnly? ExpiresOn, uint? RowVersion);

/// <summary>The body of <c>POST /api/vehicle-assignments</c>.</summary>
/// <param name="StartDate">Today or earlier; today when left out.</param>
public sealed record AssignVehicleRequest(Guid? VehicleId, Guid? DriverId, DateOnly? StartDate = null);

/// <summary>The body of <c>POST /api/vehicle-assignments/{id}/end</c>.</summary>
/// <param name="EndDate">From the start date to today; today when left out.</param>
public sealed record EndAssignmentRequest(DateOnly? EndDate = null);

/// <summary>The body of <c>POST /api/vehicle-assignments/{id}/return</c>.</summary>
/// <param name="ReadingKm">The last odometer reading, 0 to 2,000,000 and not lower than the latest (FR-V3a); optional.</param>
public sealed record ReturnVehicleRequest(int? ReadingKm = null);

public sealed class ListDriversRequestValidator : AbstractValidator<ListDriversRequest>
{
    public ListDriversRequestValidator()
    {
        RuleFor(r => r.Page).GreaterThanOrEqualTo(1);
        RuleFor(r => r.PageSize).InclusiveBetween(1, ListDriversRequest.MaxPageSize);

        // The rows to skip must fit in an int (as ListUsersRequestValidator).
        RuleFor(r => r.Page)
            .Must((r, page) => ((long)page - 1) * r.PageSize <= int.MaxValue)
            .When(r => r.Page >= 1 && r.PageSize is >= 1 and <= ListDriversRequest.MaxPageSize)
            .WithMessage("The page is too far into the list.");
        RuleFor(r => r.Search).MaximumLength(Driver.NameMaxLength);
        RuleFor(r => r.Status).Must(s => ApiCodes.Parse<DriverStatus>(s) is not null).WithMessage("Use active or archived.");
        RuleFor(r => r.LicenceStatus)
            .Must(s => ApiCodes.Parse<LicenceStatus>(s) is not null)
            .When(r => r.LicenceStatus is not null)
            .WithMessage($"Use one of: {string.Join(", ", ApiCodes.All<LicenceStatus>())}.");
        RuleFor(r => r.Sort)
            .Must(s => s is "name" or "-name" or "licenceExpiresOn" or "-licenceExpiresOn")
            .WithMessage("Sort by name or licenceExpiresOn, with - for descending.");
    }
}

/// <summary>The Domain's rule for a driver's name, checked first so the caller gets 400 on the field.</summary>
internal static class DriverNameRule
{
    public static IRuleBuilderOptions<T, string?> DriverName<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(n => n?.Trim() is { Length: >= 1 and <= Driver.NameMaxLength })
            .WithMessage($"A name has 1 to {Driver.NameMaxLength} characters.")
            .Must(n => n is null || UserFields.IsPlainText(n.Trim()))
            .WithMessage(UserFields.PlainTextMessage);
}

public sealed class CreateDriverRequestValidator : AbstractValidator<CreateDriverRequest>
{
    public CreateDriverRequestValidator() => RuleFor(r => r.Name).DriverName();
}

public sealed class UpdateDriverRequestValidator : AbstractValidator<UpdateDriverRequest>
{
    public UpdateDriverRequestValidator()
    {
        RuleFor(r => r.Name).DriverName();

        // A missing version is refused, not taken as 0.
        RuleFor(r => r.RowVersion).NotNull();
    }
}

public sealed class DriverVersionRequestValidator : AbstractValidator<DriverVersionRequest>
{
    public DriverVersionRequestValidator() => RuleFor(r => r.RowVersion).NotNull();
}

public sealed class LinkDriverRequestValidator : AbstractValidator<LinkDriverRequest>
{
    public LinkDriverRequestValidator() => RuleFor(r => r.RowVersion).NotNull();
}

public sealed class SetLicenceRequestValidator : AbstractValidator<SetLicenceRequest>
{
    public SetLicenceRequestValidator() => RuleFor(r => r.RowVersion).NotNull();
}

public sealed class AssignVehicleRequestValidator : AbstractValidator<AssignVehicleRequest>
{
    public AssignVehicleRequestValidator()
    {
        RuleFor(r => r.VehicleId).NotNull();
        RuleFor(r => r.DriverId).NotNull();
    }
}

public sealed class ReturnVehicleRequestValidator : AbstractValidator<ReturnVehicleRequest>
{
    public ReturnVehicleRequestValidator() => RuleFor(r => r.ReadingKm).InclusiveBetween(0, OdometerReading.MaxReadingKm);
}

/// <summary>Nothing to check before the assignment is read: Domain checks the date against its start and today.</summary>
public sealed class EndAssignmentRequestValidator : AbstractValidator<EndAssignmentRequest>;
