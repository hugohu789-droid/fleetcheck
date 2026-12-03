namespace FleetCheck.Domain.Users;

/// <summary>Rules for the fields every user account has (FR-A1, FR-U1). Columns are text; lengths are checked here (docs/database.md).</summary>
public static class UserFields
{
    // The longest address SMTP can carry: the 256-character path limit of RFC 5321, less the angle brackets.
    public const int EmailMaxLength = 254;
    public const int DisplayNameMaxLength = 200;

    /// <summary>
    /// Trimmed and lower-cased, so an address matches however it is typed at sign-in and the unique
    /// index compares like with like. Only the shape is checked here (one '@' with text on both sides);
    /// whether the address works is not something a format check can tell.
    /// </summary>
    public static string Email(string email)
    {
        var value = email?.Trim().ToLowerInvariant() ?? string.Empty;
        var at = value.IndexOf('@', StringComparison.Ordinal);
        if (at <= 0 || at != value.LastIndexOf('@') || at == value.Length - 1)
        {
            throw new ArgumentException("An email address needs text before and after a single '@'.", nameof(email));
        }

        if (value.Length > EmailMaxLength)
        {
            throw new ArgumentException($"An email address can have at most {EmailMaxLength} characters.", nameof(email));
        }

        return value;
    }

    public static string DisplayName(string displayName)
    {
        var value = displayName?.Trim() ?? string.Empty;
        if (value.Length == 0)
        {
            throw new ArgumentException("A user needs a name.", nameof(displayName));
        }

        if (value.Length > DisplayNameMaxLength)
        {
            throw new ArgumentException($"A name can have at most {DisplayNameMaxLength} characters.", nameof(displayName));
        }

        return value;
    }

    /// <summary>The hash from ASP.NET Core Identity's password hasher (FR-A1); never the password itself.</summary>
    public static string PasswordHash(string passwordHash) =>
        string.IsNullOrWhiteSpace(passwordHash)
            ? throw new ArgumentException("A user needs a password hash.", nameof(passwordHash))
            : passwordHash;
}
