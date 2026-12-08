using FleetCheck.Application.Auth;
using FleetCheck.Application.Demo;
using FleetCheck.Domain.Users;
using Microsoft.Extensions.Options;

namespace FleetCheck.Api.Auth;

/// <summary>
/// FleetAdmin's two secrets, section <c>FleetAdmin</c> (SPEC FR-A4): the environment variables
/// <c>FleetAdmin__Email</c> and <c>FleetAdmin__InitialPassword</c>, from the GitHub secrets <c>FLEETADMIN_EMAIL</c>
/// and <c>FLEETADMIN_INITIAL_PASSWORD</c>, stored as Container Apps secrets. Never written in a file in the
/// repository. The deploy (main.yml, "Check the FleetAdmin secrets") does the same checks as <see cref="Validator"/>
/// before the migrations run.
/// </summary>
internal sealed class FleetAdminOptions
{
    public const string Section = "FleetAdmin";

    public string? Email { get; set; }

    public string? InitialPassword { get; set; }

    /// <summary>Both set: start-up creates FleetAdmin. Neither set (tests, local runs): nothing is created.</summary>
    public bool IsConfigured => IsSet(Email) && IsSet(InitialPassword);

    // FR-A4: a secret counts as set when it is not empty and not only white space. compose.yaml passes both as
    // empty strings when the developer's shell has none, which must count as neither set.
    private static bool IsSet(string? value) => !string.IsNullOrWhiteSpace(value);

    /// <summary>
    /// Stops the API at start-up when only one secret is set or a value is bad. The messages name the setting
    /// and never show its value.
    /// </summary>
    internal sealed class Validator : IValidateOptions<FleetAdminOptions>
    {
        private const string _emailSetting = "FleetAdmin:Email (environment variable FleetAdmin__Email)";
        private const string _passwordSetting = "FleetAdmin:InitialPassword (environment variable FleetAdmin__InitialPassword)";

        public ValidateOptionsResult Validate(string? name, FleetAdminOptions options)
        {
            var emailSet = IsSet(options.Email);
            var passwordSet = IsSet(options.InitialPassword);
            if (!emailSet && !passwordSet)
            {
                return ValidateOptionsResult.Success;
            }

            if (!emailSet || !passwordSet)
            {
                return ValidateOptionsResult.Fail($"{(emailSet ? _passwordSetting : _emailSetting)} is not set: set both FleetAdmin secrets, or neither.");
            }

            string email;
            try
            {
                email = UserFields.Email(options.Email!); // Set, checked above.
            }
            catch (ArgumentException)
            {
                return ValidateOptionsResult.Fail($"{_emailSetting} is not a valid email address.");
            }

            // The shared accounts' domain is public, and a shared Org Admin may set emails on it (FR-A4), so
            // FleetAdmin's email could otherwise be taken through the UI. UserFields.Email has trimmed and
            // lower-cased it, so any case is caught.
            if (email.EndsWith("@" + DemoAccounts.Domain, StringComparison.Ordinal))
            {
                return ValidateOptionsResult.Fail($"{_emailSetting} may not be on the shared accounts' domain {DemoAccounts.Domain}.");
            }

            // FR-A3's rules for a new password, and no NUL (SPEC 7): the length is of the value as given.
            var password = options.InitialPassword!; // Set, checked above.
            if (password.Length is < ChangePasswordRequest.NewPasswordMinLength or > ChangePasswordRequest.PasswordMaxLength)
            {
                return ValidateOptionsResult.Fail(
                    $"{_passwordSetting} must be {ChangePasswordRequest.NewPasswordMinLength} to {ChangePasswordRequest.PasswordMaxLength} characters.");
            }

            return password.Contains('\0', StringComparison.Ordinal)
                ? ValidateOptionsResult.Fail($"{_passwordSetting} may not contain NUL.")
                : ValidateOptionsResult.Success;
        }
    }
}
