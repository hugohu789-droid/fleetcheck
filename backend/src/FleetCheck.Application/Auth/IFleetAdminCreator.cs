namespace FleetCheck.Application.Auth;

/// <summary>
/// Creates FleetAdmin, the Super Admin, from its two secrets at start-up (SPEC FR-A4): only when no platform
/// user has the email and no organisation user has it either. Never changes an existing account. Database
/// errors are logged, never thrown, so the API starts without it and the next start tries again.
/// </summary>
public interface IFleetAdminCreator
{
    /// <param name="email">A valid email, not on the shared accounts' domain; checked at start-up first.</param>
    /// <param name="initialPassword">8 to 256 characters, no NUL; checked at start-up first.</param>
    Task CreateAsync(string email, string initialPassword, CancellationToken cancellationToken);
}
