using FleetCheck.Application.Authorization;

namespace FleetCheck.Application.Demo;

/// <summary>
/// Use case for <c>GET /api/auth/demo-accounts</c>: the four demo accounts for the login page (FR-A4), only
/// in demo mode. Read from <see cref="DemoAccounts"/>, the list the seeder writes, not from the database:
/// the accounts are fixed and public, and listing them reads no organisation's data.
/// </summary>
/// <remarks>Takes the bound <see cref="DemoOptions"/> itself (registered by Api), so Application needs no options package.</remarks>
public sealed class GetDemoAccounts(DemoOptions options)
{
    /// <exception cref="DemoModeOffException">Demo mode is off.</exception>
    public IReadOnlyList<DemoAccountResponse> Execute()
    {
        if (!options.Enabled)
        {
            throw new DemoModeOffException();
        }

        return [.. DemoAccounts.All.Select(a => new DemoAccountResponse(
            a.Email, a.DisplayName, SystemRoles.All.Single(r => r.Code == a.RoleCode).Name, a.Organisation, DemoAccounts.Password))];
    }
}
