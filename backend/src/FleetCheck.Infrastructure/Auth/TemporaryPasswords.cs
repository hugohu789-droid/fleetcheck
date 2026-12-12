using System.Security.Cryptography;

namespace FleetCheck.Infrastructure.Auth;

/// <summary>
/// Temporary passwords (FR-T5, FR-U1; specs/backend-architecture.md): 16 letters and digits that cannot be misread for
/// one another (no 0/O, 1/l/I), for a password read off a screen, from a cryptographic random source. Never logged.
/// </summary>
internal static class TemporaryPasswords
{
    private const string _alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789";
    private const int _length = 16;

    public static string New() => RandomNumberGenerator.GetString(_alphabet, _length);
}
