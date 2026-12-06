using FleetCheck.Application.Auth;
using Microsoft.AspNetCore.Identity;

namespace FleetCheck.Api.Auth;

/// <summary>ASP.NET Core Identity's password hasher (FR-A1): PBKDF2 with a per-password salt.</summary>
/// <remarks>The hasher is injected (a singleton <see cref="PasswordHasher{TUser}"/>) so a test can see that a miss still hashes.</remarks>
internal sealed class PasswordVerifier(IPasswordHasher<object> hasher) : IPasswordVerifier
{
    // The hasher does not use the user object; a plain object stands in for it.
    private static readonly object _user = new();

    // Checked against when no account matches the email, so the miss costs one hash like a real check.
    // The password behind it is random and thrown away, so nothing can match it.
    private readonly string _noAccountHash = hasher.HashPassword(_user, Guid.NewGuid().ToString());

    public bool Verify(string? passwordHash, string password)
    {
        var result = hasher.VerifyHashedPassword(_user, passwordHash ?? _noAccountHash, password);

        // SuccessRehashNeeded (a hash from older hasher settings) is still the right password. Sign-in does not
        // rehash it; a password change (FR-A3) writes a new hash with the current settings.
        return passwordHash is not null && result != PasswordVerificationResult.Failed;
    }
}
