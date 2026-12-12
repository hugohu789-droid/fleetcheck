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

        if (!IsPlainText(value))
        {
            throw new ArgumentException(PlainTextMessage, nameof(displayName));
        }

        return value;
    }

    public const int PhoneMaxLength = 30;
    public const int JobTitleMaxLength = 100;

    /// <summary>
    /// An optional one-line field (phone, job title, FR-U1): trimmed, null when blank, at most
    /// <paramref name="maxLength"/> characters and plain text.
    /// </summary>
    public static string? Optional(string? value, int maxLength, string name)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        if (trimmed.Length > maxLength)
        {
            throw new ArgumentException($"At most {maxLength} characters.", name);
        }

        if (!IsPlainText(trimmed))
        {
            throw new ArgumentException(PlainTextMessage, name);
        }

        return trimmed;
    }

    public const string PlainTextMessage = "A name cannot contain control characters or unpaired surrogates.";

    /// <summary>
    /// False when the text has a control character (C0, DEL or C1) or a surrogate that is not half of a
    /// high-then-low pair. PostgreSQL's text refuses NUL, and a lone surrogate has no UTF-8 form, so either
    /// would fail the save; the other control characters have no place in a name either. A whole pair (a
    /// character outside the BMP, such as an emoji) is fine.
    /// </summary>
    public static bool IsPlainText(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            if (char.IsControl(c) || char.IsLowSurrogate(c))
            {
                return false;
            }

            if (char.IsHighSurrogate(c))
            {
                if (i + 1 == value.Length || !char.IsLowSurrogate(value[i + 1]))
                {
                    return false;
                }

                i++; // The low half of the pair is checked.
            }
        }

        return true;
    }

    /// <summary>The hash from ASP.NET Core Identity's password hasher (FR-A1); never the password itself.</summary>
    public static string PasswordHash(string passwordHash) =>
        string.IsNullOrWhiteSpace(passwordHash)
            ? throw new ArgumentException("A user needs a password hash.", nameof(passwordHash))
            : passwordHash;
}
