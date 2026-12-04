namespace FleetCheck.Domain.Users;

/// <summary>
/// What demo accounts may not do (FR-A4). Their user names and password are public (shown on the login
/// page in demo mode), so anyone can sign in as them. Changing the password would lock everyone else out,
/// and deleting organisations or users would empty the demo for the next visitor. This holds for the demo
/// Super Admin too. The delete operations (FR-T1, FR-U1) are not built yet; they call
/// <see cref="EnsureMayDelete"/> with the signed-in account, so they inherit the rule.
/// </summary>
public static class DemoAccountRules
{
    /// <exception cref="DemoAccountRestrictedException">The account is a demo account.</exception>
    public static void EnsureMayChangePassword(IUserAccount account)
    {
        if (account.IsDemo)
        {
            throw new DemoAccountRestrictedException("A demo account's password cannot be changed.");
        }
    }

    /// <summary>For deleting an organisation or a user; <paramref name="actor"/> is the account doing it.</summary>
    /// <exception cref="DemoAccountRestrictedException">The actor is a demo account.</exception>
    public static void EnsureMayDelete(IUserAccount actor)
    {
        if (actor.IsDemo)
        {
            throw new DemoAccountRestrictedException("A demo account cannot delete organisations or users.");
        }
    }
}
