using FleetCheck.Application.Authorization;
using FleetCheck.Domain.Users;
using FluentValidation;

namespace FleetCheck.Application.Users;

/// <summary>The rules shared by create and edit (FR-U1, FR-U2), each the Domain's own, checked first for a named 400.</summary>
internal static class UserFieldRules
{
    /// <summary>The roles an Org Admin may give with the fixed roles (task 2); a platform role is never one (FR-U2).</summary>
    public static readonly IReadOnlySet<string> OrganisationRoles = new HashSet<string>(StringComparer.Ordinal)
    {
        SystemRoles.OrgAdmin,
        SystemRoles.OrgUser,
    };

    public static void Apply<T>(AbstractValidator<T> validator, bool rolesRequired)
        where T : IUserFields
    {
        validator.RuleFor(r => r.DisplayName)
            .NotEmpty()
            .Must(name => name is null || name.Trim().Length <= UserFields.DisplayNameMaxLength)
            .WithMessage($"A name can have at most {UserFields.DisplayNameMaxLength} characters.")
            .Must(name => name is null || UserFields.IsPlainText(name.Trim()))
            .WithMessage(UserFields.PlainTextMessage);
        Optional(validator, r => r.Phone, UserFields.PhoneMaxLength);
        Optional(validator, r => r.JobTitle, UserFields.JobTitleMaxLength);
        validator.RuleFor(r => r.Roles)
            .NotEmpty()
            .When(r => rolesRequired || r.Roles is not null)
            .WithMessage("Give the user at least one role.");
        validator.RuleFor(r => r.Roles)
            .Must(roles => roles is null || roles.All(r => r is not null && OrganisationRoles.Contains(r)))
            .WithMessage("Only organisation roles can be given.");
    }

    public static void ApplyEmail<T>(AbstractValidator<T> validator, System.Linq.Expressions.Expression<Func<T, string?>> email) =>
        validator.RuleFor(email)
            .NotEmpty()
            .Must(value => value is null || IsEmail(value))
            .WithMessage("Enter a valid email.");

    // The Domain's shape rule (UserFields.Email): one '@' with text on both sides, within the length.
    private static bool IsEmail(string email)
    {
        try
        {
            _ = UserFields.Email(email);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static void Optional<T>(AbstractValidator<T> validator, System.Linq.Expressions.Expression<Func<T, string?>> field, int max)
        where T : IUserFields =>
        validator.RuleFor(field)
            .Must(v => v is null || v.Trim().Length <= max)
            .WithMessage($"At most {max} characters.")
            .Must(v => v is null || UserFields.IsPlainText(v.Trim()))
            .WithMessage(UserFields.PlainTextMessage);
}

public sealed class CreateUserRequestValidator : AbstractValidator<CreateUserRequest>
{
    public CreateUserRequestValidator()
    {
        UserFieldRules.ApplyEmail(this, r => r.Email);
        UserFieldRules.Apply(this, rolesRequired: true);
    }
}

public sealed class UpdateUserRequestValidator : AbstractValidator<UpdateUserRequest>
{
    public UpdateUserRequestValidator()
    {
        UserFieldRules.Apply(this, rolesRequired: false);

        // A missing version is refused, not taken as 0.
        RuleFor(r => r.RowVersion).NotNull();
    }
}

public sealed class UserVersionRequestValidator : AbstractValidator<UserVersionRequest>
{
    public UserVersionRequestValidator() => RuleFor(r => r.RowVersion).NotNull();
}
