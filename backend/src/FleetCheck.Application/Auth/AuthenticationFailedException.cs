namespace FleetCheck.Application.Auth;

/// <summary>
/// Sign-in failed, or the signed-in user's account can no longer be used. Returned as 401 with the
/// same message whatever the reason, so the response does not tell an attacker which part was wrong.
/// </summary>
public sealed class AuthenticationFailedException(string message) : Exception(message)
{
    public const string SignInFailed = "The email or password is incorrect.";
    public const string SessionInvalid = "The session is no longer valid. Sign in again.";
}
