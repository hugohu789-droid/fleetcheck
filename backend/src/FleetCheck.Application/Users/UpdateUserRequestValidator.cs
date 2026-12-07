using FleetCheck.Domain.Users;
using FluentValidation;

namespace FleetCheck.Application.Users;

public sealed class UpdateUserRequestValidator : AbstractValidator<UpdateUserRequest>
{
    public UpdateUserRequestValidator()
    {
        // The Domain's rule (UserFields.DisplayName), checked here first so the caller gets 400 with the field named.
        RuleFor(r => r.DisplayName)
            .NotEmpty()
            .Must(name => name is null || name.Trim().Length <= UserFields.DisplayNameMaxLength)
            .WithMessage($"A name can have at most {UserFields.DisplayNameMaxLength} characters.")
            .Must(name => name is null || UserFields.IsPlainText(name.Trim()))
            .WithMessage(UserFields.PlainTextMessage);

        // A missing version is refused, not taken as 0.
        RuleFor(r => r.RowVersion).NotNull();
    }
}
