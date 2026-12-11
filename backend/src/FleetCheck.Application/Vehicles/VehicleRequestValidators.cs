using FleetCheck.Application.Common;
using FleetCheck.Domain.Vehicles;
using FluentValidation;

namespace FleetCheck.Application.Vehicles;

/// <summary>
/// The Domain's rules for a vehicle's facts (<see cref="Vehicle"/>), checked here first so the caller gets 400 with
/// each field named, and the year's upper bound, which needs today's date (specs/vehicles.md, Demo v1, Data).
/// </summary>
public sealed class VehicleFieldsValidator : AbstractValidator<IVehicleFields>
{
    public VehicleFieldsValidator(IBusinessDate businessDate)
    {
        RuleFor(r => r.Plate).Must(p => Trimmed(p) is { Length: >= 1 and <= Vehicle.PlateMaxLength })
            .WithMessage($"A plate has 1 to {Vehicle.PlateMaxLength} characters.");
        RuleFor(r => r.Vin).Must(v => Trimmed(v) is null or "" or { Length: Vehicle.VinLength })
            .WithMessage($"A VIN has {Vehicle.VinLength} characters, or leave it empty.");
        RuleFor(r => r.Make).Must(m => Trimmed(m) is { Length: >= 1 and <= Vehicle.MakeModelMaxLength })
            .WithMessage($"A make has 1 to {Vehicle.MakeModelMaxLength} characters.");
        RuleFor(r => r.Model).Must(m => Trimmed(m) is { Length: >= 1 and <= Vehicle.MakeModelMaxLength })
            .WithMessage($"A model has 1 to {Vehicle.MakeModelMaxLength} characters.");

        // Next year is allowed: a new model year is sold before its year starts.
        RuleFor(r => r.Year).NotNull()
            .Must(y => y >= Vehicle.MinYear && y <= businessDate.Today.Year + 1)
            .When(r => r.Year is not null, ApplyConditionTo.CurrentValidator)
            .WithMessage(_ => $"A year is {Vehicle.MinYear} to {businessDate.Today.Year + 1}.");
        RuleFor(r => r.JurisdictionCode).Must(j => j is not null && Jurisdictions.All.Contains(j))
            .WithMessage($"Use one of: {string.Join(", ", Jurisdictions.All)}.");
        RuleFor(r => r.Use).Must(u => ApiCodes.Parse<VehicleUse>(u) is not null)
            .WithMessage($"Use one of: {string.Join(", ", ApiCodes.All<VehicleUse>())}.");
        RuleFor(r => r.GvmKg).NotNull().InclusiveBetween(1, Vehicle.MaxGvmKg);
        RuleFor(r => r.FuelType).Must(f => ApiCodes.Parse<FuelType>(f) is not null)
            .WithMessage($"Use one of: {string.Join(", ", ApiCodes.All<FuelType>())}.");
    }

    private static string? Trimmed(string? value) => value?.Trim();
}

public sealed class CreateVehicleRequestValidator : AbstractValidator<CreateVehicleRequest>
{
    // An archived vehicle is not created; it is archived later through the status endpoint.
    private static readonly OperationalStatus[] _startStatuses = [OperationalStatus.InService, OperationalStatus.OffRoad];

    public CreateVehicleRequestValidator(IBusinessDate businessDate)
    {
        Include(new VehicleFieldsValidator(businessDate));
        RuleFor(r => r.OperationalStatus)
            .Must(s => ApiCodes.Parse<OperationalStatus>(s) is { } status && _startStatuses.Contains(status))
            .WithMessage($"Use one of: {string.Join(", ", _startStatuses.Select(ApiCodes.Of))}.");
    }
}

public sealed class UpdateVehicleRequestValidator : AbstractValidator<UpdateVehicleRequest>
{
    public UpdateVehicleRequestValidator(IBusinessDate businessDate)
    {
        Include(new VehicleFieldsValidator(businessDate));

        // A missing version is refused, not taken as 0.
        RuleFor(r => r.RowVersion).NotNull();
    }
}

public sealed class ChangeVehicleStatusRequestValidator : AbstractValidator<ChangeVehicleStatusRequest>
{
    public ChangeVehicleStatusRequestValidator()
    {
        RuleFor(r => r.OperationalStatus).Must(s => ApiCodes.Parse<OperationalStatus>(s) is not null)
            .WithMessage($"Use one of: {string.Join(", ", ApiCodes.All<OperationalStatus>())}.");
        RuleFor(r => r.RowVersion).NotNull();
    }
}

/// <summary>The Domain's rules for a record (<see cref="ComplianceRecord"/>), each on its own field.</summary>
public sealed class AddComplianceRecordRequestValidator : AbstractValidator<AddComplianceRecordRequest>
{
    public AddComplianceRecordRequestValidator()
    {
        RuleFor(r => r.ObligationCode).Must(c => ApiCodes.Parse<ObligationCode>(c) is not null)
            .WithMessage($"Use one of: {string.Join(", ", ApiCodes.All<ObligationCode>())}.");
        RuleFor(r => r.IssuedOn).NotNull();

        // RUC is limited by distance, the others by a printed expiry date: never both (FR-C3a).
        When(r => r.ObligationCode == ApiCodes.Of(ObligationCode.Ruc), () =>
        {
            RuleFor(r => r.ExpiryDate).Null().WithMessage("A RUC licence has no expiry date; give its end reading.");
            RuleFor(r => r.EndOdometerKm).NotNull().WithMessage("Give the reading the RUC licence runs to.")
                .InclusiveBetween(0, OdometerReading.MaxReadingKm);
        }).Otherwise(() =>
        {
            RuleFor(r => r.ExpiryDate).NotNull().WithMessage("Give the expiry date printed on the record.")
                .GreaterThanOrEqualTo(r => r.IssuedOn).When(r => r.IssuedOn is not null, ApplyConditionTo.CurrentValidator)
                .WithMessage("The expiry date is on or after the issue date.");
            RuleFor(r => r.EndOdometerKm).Null().WithMessage("Only a RUC licence has an end reading.");
        });

        RuleFor(r => r.CertificateNumber).Must(c => (c?.Trim().Length ?? 0) <= ComplianceRecord.CertificateNumberMaxLength)
            .WithMessage($"A certificate number has at most {ComplianceRecord.CertificateNumberMaxLength} characters.");
        RuleFor(r => r.Notes).Must(n => (n?.Trim().Length ?? 0) <= ComplianceRecord.NotesMaxLength)
            .WithMessage($"Notes have at most {ComplianceRecord.NotesMaxLength} characters.");
    }
}

public sealed class AddOdometerReadingRequestValidator : AbstractValidator<AddOdometerReadingRequest>
{
    public AddOdometerReadingRequestValidator()
    {
        RuleFor(r => r.ReadingKm).NotNull().InclusiveBetween(0, OdometerReading.MaxReadingKm);
    }
}
