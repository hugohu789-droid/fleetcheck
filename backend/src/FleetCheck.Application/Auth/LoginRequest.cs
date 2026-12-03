using System.ComponentModel.DataAnnotations;
using FleetCheck.Domain.Users;

namespace FleetCheck.Application.Auth;

/// <summary>Body of <c>POST /api/auth/login</c> (FR-A1).</summary>
/// <param name="Email">Matched without regard to case or surrounding spaces.</param>
/// <param name="Password">At most <see cref="PasswordMaxLength"/> characters, so a huge value cannot tie up the hasher.</param>
public sealed record LoginRequest(
    [Required, MaxLength(UserFields.EmailMaxLength)] string Email,
    [Required, MaxLength(LoginRequest.PasswordMaxLength)] string Password)
{
    public const int PasswordMaxLength = 256;
}
