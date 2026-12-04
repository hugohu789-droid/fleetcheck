namespace FleetCheck.Application.Auth;

/// <summary>Hashes a password with ASP.NET Core Identity's password hasher (FR-A1), as sign-in verifies it. Implemented in Api.</summary>
public interface IPasswordHashing
{
    string Hash(string password);
}
