using FleetCheck.Application.Auth;
using Microsoft.AspNetCore.Identity;

namespace FleetCheck.Api.Auth;

/// <summary>ASP.NET Core Identity's password hasher (FR-A1): PBKDF2 with a per-password salt.</summary>
internal sealed class PasswordVerifier : IPasswordVerifier
{
    // The hasher does not use the user object; a plain object stands in for it.
    private static readonly object _user = new();
    private static readonly PasswordHasher<object> _hasher = new();

    // Checked against when no account matches the email, so the miss costs one hash like a real check.
    // The password behind it is random and thrown away, so nothing can match it.
    private static readonly string _noAccountHash = _hasher.HashPassword(_user, Guid.NewGuid().ToString());

    public bool Verify(string? passwordHash, string password)
    {
        var result = _hasher.VerifyHashedPassword(_user, passwordHash ?? _noAccountHash, password);

        // SuccessRehashNeeded (a hash from older hasher settings) is still the right password. Rehashing it
        // means writing the account, which comes with change password (FR-A3).
        return passwordHash is not null && result != PasswordVerificationResult.Failed;
    }
}
