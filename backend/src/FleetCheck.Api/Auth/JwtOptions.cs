using Microsoft.Extensions.Options;

namespace FleetCheck.Api.Auth;

/// <summary>
/// Access token settings, section <c>Jwt</c>. The key comes from the <c>Jwt__SigningKey</c> environment
/// variable: the <c>JWT_SIGNING_KEY</c> GitHub secret, stored as a Container Apps secret in production.
/// Anyone with the key can sign a token for any user, Super Admin included, so it is never written in a
/// file in the repository.
/// </summary>
internal sealed class JwtOptions
{
    public const string Section = "Jwt";

    /// <summary>The fixed values every token is issued with and checked against.</summary>
    public const string Issuer = "fleetcheck";

    public const string Audience = "fleetcheck-api";

    /// <summary>FR-A2: a short-lived access token. Renewing it with a refresh token is a later I1 task.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);

    /// <summary>HS256 needs a key of at least 256 bits (RFC 7518, section 3.2).</summary>
    public const int MinimumKeyBytes = 32;

    /// <summary>The HMAC key, base64. Generate one with <c>openssl rand -base64 48</c>. Checked by <see cref="Validator"/>.</summary>
    public string SigningKey { get; set; } = string.Empty;

    /// <summary>The decoded key. Only called after <see cref="Validator"/> has passed at start-up.</summary>
    public byte[] SigningKeyBytes() => Convert.FromBase64String(SigningKey);

    /// <summary>Stops the app at start-up when the key is missing, not base64, too short, or one byte repeated.</summary>
    internal sealed class Validator : IValidateOptions<JwtOptions>
    {
        public ValidateOptionsResult Validate(string? name, JwtOptions options)
        {
            // The message names the setting but never shows its value.
            const string setting = "Jwt:SigningKey (environment variable Jwt__SigningKey)";
            if (string.IsNullOrWhiteSpace(options.SigningKey))
            {
                return ValidateOptionsResult.Fail($"{setting} is not set.");
            }

            var bytes = new byte[options.SigningKey.Length];
            if (!Convert.TryFromBase64String(options.SigningKey, bytes, out var length))
            {
                return ValidateOptionsResult.Fail($"{setting} is not base64.");
            }

            if (length < MinimumKeyBytes)
            {
                return ValidateOptionsResult.Fail($"{setting} must decode to at least {MinimumKeyBytes} bytes.");
            }

            // A placeholder such as 32 zero bytes is long enough but not secret. The deploy step refuses the
            // same keys, but a key set another way (by hand in Container Apps) only meets this check.
            var key = bytes.AsSpan(0, length);
            return !key.ContainsAnyExcept(key[0])
                ? ValidateOptionsResult.Fail($"{setting} decodes to the same byte repeated; use a random key.")
                : ValidateOptionsResult.Success;
        }
    }
}
