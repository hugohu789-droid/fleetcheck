using FleetCheck.Domain.Compliance;
using FleetCheck.Domain.Vehicles;
using FluentValidation;

namespace FleetCheck.Application.Vehicles;

public sealed class ListVehiclesRequestValidator : AbstractValidator<ListVehiclesRequest>
{
    public ListVehiclesRequestValidator()
    {
        RuleFor(r => r.Page).GreaterThanOrEqualTo(1);
        RuleFor(r => r.PageSize).InclusiveBetween(1, ListVehiclesRequest.MaxPageSize);

        // The rows to skip, (Page - 1) * PageSize, must fit in an int (as ListUsersRequestValidator).
        RuleFor(r => r.Page)
            .Must((r, page) => ((long)page - 1) * r.PageSize <= int.MaxValue)
            .When(r => r.Page >= 1 && r.PageSize is >= 1 and <= ListVehiclesRequest.MaxPageSize)
            .WithMessage("The page is too far into the list.");

        RuleFor(r => r.Search).MaximumLength(ListVehiclesRequest.SearchMaxLength);
        RuleFor(r => r.OperationalStatus)
            .Must(v => ApiCodes.Parse<OperationalStatus>(v) is not null)
            .When(r => r.OperationalStatus is not null)
            .WithMessage($"Use one of: {string.Join(", ", ApiCodes.All<OperationalStatus>())}.");
        RuleFor(r => r.ComplianceStatus)
            .Must(v => ApiCodes.Parse<ComplianceStatus>(v) is not null)
            .When(r => r.ComplianceStatus is not null)
            .WithMessage($"Use one of: {string.Join(", ", ApiCodes.All<ComplianceStatus>())}.");
        RuleFor(r => r.NotRoadLegal).Equal(true).When(r => r.NotRoadLegal is not null).WithMessage("Send true, or leave it out.");
        RuleFor(r => r.AssignedToMe).Equal(true).When(r => r.AssignedToMe is not null).WithMessage("Send true, or leave it out.");
        RuleFor(r => r.Sort)
            .Must(s => s is not null && ListVehiclesRequest.SortFields.Contains(s.StartsWith('-') ? s[1..] : s)) // Null for an empty ?sort=.
            .WithMessage($"Sort by one of: {string.Join(", ", ListVehiclesRequest.SortFields)}, with - for descending.");
    }
}
