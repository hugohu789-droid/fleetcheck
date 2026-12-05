using FluentValidation;

namespace FleetCheck.Application.Auth;

/// <summary>
/// The checks on the request alone (SPEC FR-A3), which run before the demo check and the current password.
/// They read no account data, so their answer is the same whether the current password sent is right or
/// wrong: a stolen access token cannot confirm a guess by sending an invalid new password.
/// </summary>
public sealed class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequest>
{
    public ChangePasswordRequestValidator()
    {
        RuleFor(r => r.CurrentPassword).NotEmpty().MaximumLength(ChangePasswordRequest.PasswordMaxLength);

        // No rules on kinds of characters (SPEC FR-A3). "Differs" compares the two values as sent, ordinal.
        // NotEmpty also refuses only white space, as sign-in does (LoginRequestValidator): such a password could
        // never be used to sign in.
        RuleFor(r => r.NewPassword)
            .NotEmpty()
            .Length(ChangePasswordRequest.NewPasswordMinLength, ChangePasswordRequest.PasswordMaxLength)
            .NotEqual(r => r.CurrentPassword, StringComparer.Ordinal)
            .WithMessage("The new password must differ from the current one.");
    }
}
