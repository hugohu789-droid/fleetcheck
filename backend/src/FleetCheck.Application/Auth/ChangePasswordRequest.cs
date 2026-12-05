namespace FleetCheck.Application.Auth;

/// <summary>Body of <c>POST /api/auth/change-password</c> (FR-A3). Checked by <see cref="ChangePasswordRequestValidator"/>.</summary>
/// <param name="CurrentPassword">At most <see cref="PasswordMaxLength"/> characters, the sign-in cap (FR-A1).</param>
/// <param name="NewPassword"><see cref="NewPasswordMinLength"/> to <see cref="PasswordMaxLength"/> characters, different from <paramref name="CurrentPassword"/>.</param>
public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword)
{
    public const int NewPasswordMinLength = 8;

    /// <summary>The sign-in cap (<see cref="LoginRequest.PasswordMaxLength"/>), so a huge value cannot tie up the hasher.</summary>
    public const int PasswordMaxLength = LoginRequest.PasswordMaxLength;
}
