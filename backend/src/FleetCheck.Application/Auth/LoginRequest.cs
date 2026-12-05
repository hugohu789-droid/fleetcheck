using FleetCheck.Domain.Users;

namespace FleetCheck.Application.Auth;

/// <summary>Body of <c>POST /api/auth/login</c> (FR-A1). Checked by <see cref="LoginRequestValidator"/>.</summary>
/// <param name="Email">Matched without regard to case or surrounding spaces.</param>
/// <param name="Password">At most <see cref="PasswordMaxLength"/> characters, so a huge value cannot tie up the hasher.</param>
public sealed record LoginRequest(string Email, string Password)
{
    public const int PasswordMaxLength = 256;

    /// <summary>The longest email an account can have (<see cref="UserFields.EmailMaxLength"/>).</summary>
    public const int EmailMaxLength = UserFields.EmailMaxLength;
}
