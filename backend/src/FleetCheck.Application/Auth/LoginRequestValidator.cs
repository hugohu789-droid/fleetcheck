using FleetCheck.Domain.Users;
using FluentValidation;

namespace FleetCheck.Application.Auth;

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(r => r.Email).NotEmpty().MaximumLength(UserFields.EmailMaxLength);
        RuleFor(r => r.Password).NotEmpty().MaximumLength(LoginRequest.PasswordMaxLength);
    }
}
