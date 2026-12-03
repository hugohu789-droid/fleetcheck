namespace FleetCheck.Application.Auth;

/// <summary>Checks a password against a stored hash (ASP.NET Core Identity's hasher, FR-A1). Implemented in Api.</summary>
public interface IPasswordVerifier
{
    /// <summary>
    /// True when <paramref name="password"/> matches <paramref name="passwordHash"/>. With no hash (no
    /// such account) it still hashes the password once and returns false, so an unknown email takes as
    /// long to refuse as a wrong password.
    /// </summary>
    bool Verify(string? passwordHash, string password);
}
