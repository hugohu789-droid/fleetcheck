using FleetCheck.Application.Vehicles;
using FleetCheck.Domain.LogEntries;
using FluentValidation;

namespace FleetCheck.Application.LogEntries;

/// <summary>What can be checked without knowing the entry's type.</summary>
public sealed class LogEntryFieldsValidator : AbstractValidator<ILogEntryFields>
{
    public LogEntryFieldsValidator()
    {
        RuleFor(r => r.Date).NotNull();
        RuleFor(r => r.PaymentMethod).Must(v => v is null || ApiCodes.Parse<PaymentMethod>(v) is not null)
            .WithMessage($"Use one of: {string.Join(", ", ApiCodes.All<PaymentMethod>())}.");
        RuleFor(r => r.ChargingPlace).Must(v => v is null || ApiCodes.Parse<ChargingPlace>(v) is not null)
            .WithMessage($"Use one of: {string.Join(", ", ApiCodes.All<ChargingPlace>())}.");
    }
}

public sealed class CreateLogEntryRequestValidator : AbstractValidator<CreateLogEntryRequest>
{
    // A compliance entry is made with its record, so that one cost is one entry.
    private static readonly LogEntryType[] _byHand = [.. Enum.GetValues<LogEntryType>().Where(t => t != LogEntryType.Compliance)];

    public CreateLogEntryRequestValidator()
    {
        Include(new LogEntryFieldsValidator());
        RuleFor(r => r.VehicleId).NotNull();
        RuleFor(r => r.Type).Must(t => ApiCodes.Parse<LogEntryType>(t) is { } type && _byHand.Contains(type))
            .WithMessage($"Use one of: {string.Join(", ", _byHand.Select(ApiCodes.Of))}.");

        // The type's own fields, by the Domain's rules.
        RuleFor(r => r).Custom((r, context) =>
        {
            if (r.Date is not null && ApiCodes.Parse<LogEntryType>(r.Type) is { } type)
            {
                foreach (var (field, message) in r.ToDetails().Check(type))
                {
                    context.AddFailure(field, message);
                }
            }
        });
    }
}

/// <summary>The type is the stored entry's, so its own fields are checked once the entry is loaded.</summary>
public sealed class UpdateLogEntryRequestValidator : AbstractValidator<UpdateLogEntryRequest>
{
    public UpdateLogEntryRequestValidator()
    {
        Include(new LogEntryFieldsValidator());
        RuleFor(r => r.RowVersion).NotNull();
    }
}

public sealed class RemoveLogEntryRequestValidator : AbstractValidator<RemoveLogEntryRequest>
{
    public RemoveLogEntryRequestValidator()
    {
        RuleFor(r => r.RowVersion).NotNull();
    }
}

public sealed class ListLogEntriesRequestValidator : AbstractValidator<ListLogEntriesRequest>
{
    public ListLogEntriesRequestValidator()
    {
        RuleFor(r => r.Page).GreaterThanOrEqualTo(1);
        RuleFor(r => r.PageSize).InclusiveBetween(1, ListLogEntriesRequest.MaxPageSize);

        // The rows to skip, (Page - 1) * PageSize, must fit in an int (as ListVehiclesRequestValidator).
        RuleFor(r => r.Page)
            .Must((r, page) => ((long)page - 1) * r.PageSize <= int.MaxValue)
            .When(r => r.Page >= 1 && r.PageSize is >= 1 and <= ListLogEntriesRequest.MaxPageSize)
            .WithMessage("The page is too far into the list.");

        RuleFor(r => r.Type).Must(v => v is null || ApiCodes.Parse<LogEntryType>(v) is not null)
            .WithMessage($"Use one of: {string.Join(", ", ApiCodes.All<LogEntryType>())}.");
        RuleFor(r => r.Menu).Must(v => v is null || ApiCodes.Parse<LogEntryMenu>(v) is not null)
            .WithMessage($"Use one of: {string.Join(", ", ApiCodes.All<LogEntryMenu>())}.");
        RuleFor(r => r.PaymentMethod).Must(v => v is null || ApiCodes.Parse<PaymentMethod>(v) is not null)
            .WithMessage($"Use one of: {string.Join(", ", ApiCodes.All<PaymentMethod>())}.");
        RuleFor(r => r.To).GreaterThanOrEqualTo(r => r.From).When(r => r.From is not null && r.To is not null)
            .WithMessage("The last date is on or after the first.");
        RuleFor(r => r.Sort)
            .Must(s => s is not null && ListLogEntriesRequest.SortFields.Contains(s.StartsWith('-') ? s[1..] : s)) // Null for an empty ?sort=.
            .WithMessage($"Sort by one of: {string.Join(", ", ListLogEntriesRequest.SortFields)}, with - for descending.");
    }
}
