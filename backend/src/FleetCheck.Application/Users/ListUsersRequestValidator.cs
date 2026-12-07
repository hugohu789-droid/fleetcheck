using FluentValidation;

namespace FleetCheck.Application.Users;

public sealed class ListUsersRequestValidator : AbstractValidator<ListUsersRequest>
{
    public ListUsersRequestValidator()
    {
        RuleFor(r => r.Page).GreaterThanOrEqualTo(1);
        RuleFor(r => r.PageSize).InclusiveBetween(1, ListUsersRequest.MaxPageSize);

        // The rows to skip, (Page - 1) * PageSize, must fit in an int: a larger page would overflow the skip and
        // fail with 500 instead of answering. Computed as a long so the check itself cannot overflow.
        RuleFor(r => r.Page)
            .Must((r, page) => ((long)page - 1) * r.PageSize <= int.MaxValue)
            .When(r => r.Page >= 1 && r.PageSize is >= 1 and <= ListUsersRequest.MaxPageSize)
            .WithMessage("The page is too far into the list.");
    }
}
