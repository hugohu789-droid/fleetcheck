using FleetCheck.Application.Auth;
using Microsoft.AspNetCore.Identity;

namespace FleetCheck.Api.Auth;

/// <summary>The same hasher sign-in verifies with (<see cref="PasswordVerifier"/>), for writing a password hash.</summary>
internal sealed class PasswordHashing(IPasswordHasher<object> hasher) : IPasswordHashing
{
    // The hasher does not use the user object; a plain object stands in for it.
    private static readonly object _user = new();

    public string Hash(string password) => hasher.HashPassword(_user, password);
}
