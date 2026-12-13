using FleetCheck.Application.Vehicles;
using FleetCheck.Domain.Todos;
using FluentValidation;

namespace FleetCheck.Application.Todos;

public sealed class ListTodosRequestValidator : AbstractValidator<ListTodosRequest>
{
    public ListTodosRequestValidator()
    {
        RuleFor(r => r.Page).GreaterThanOrEqualTo(1);
        RuleFor(r => r.PageSize).InclusiveBetween(1, ListTodosRequest.MaxPageSize);

        // The rows to skip, (Page - 1) * PageSize, must fit in an int (as ListVehiclesRequestValidator).
        RuleFor(r => r.Page)
            .Must((r, page) => ((long)page - 1) * r.PageSize <= int.MaxValue)
            .When(r => r.Page >= 1 && r.PageSize is >= 1 and <= ListTodosRequest.MaxPageSize)
            .WithMessage("The page is too far into the list.");

        RuleFor(r => r.Status)
            .Must(v => ApiCodes.Parse<TodoStatus>(v) is not null)
            .WithMessage($"Use one of: {string.Join(", ", ApiCodes.All<TodoStatus>())}.");
        RuleFor(r => r.Priority)
            .Must(v => ApiCodes.Parse<TodoPriority>(v) is not null)
            .When(r => r.Priority is not null)
            .WithMessage($"Use one of: {string.Join(", ", ApiCodes.All<TodoPriority>())}.");
        RuleFor(r => r.Sort)
            .Must(s => s is not null && ListTodosRequest.SortFields.Contains(s.StartsWith('-') ? s[1..] : s)) // Null for an empty ?sort=.
            .WithMessage($"Sort by one of: {string.Join(", ", ListTodosRequest.SortFields)}, with - for descending.");
    }
}

public sealed class CloseTodoRequestValidator : AbstractValidator<CloseTodoRequest>
{
    public CloseTodoRequestValidator()
    {
        RuleFor(r => r.RowVersion).NotNull().WithMessage("Send the row version you read.");
    }
}
