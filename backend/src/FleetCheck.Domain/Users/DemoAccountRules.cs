namespace FleetCheck.Domain.Users;

/// <summary>
/// The rules for shared accounts (FR-A4; flagged <c>IsDemo</c> until the <c>is_shared</c> rename). Their user names
/// and password are public, so anyone can sign in as them. A shared account cannot change its password, which
/// would lock everyone else out. Only the Super Admin may change a shared account, so the organisation's own paths
/// refuse it (<see cref="EnsureOrganisationMayChange"/>). Nothing deletes organisations or users; Infrastructure's
/// DemoDeleteInterceptor calls <see cref="EnsureMayDelete"/> with the signed-in account on every save that deletes
/// one, so a delete written later is refused for these accounts without calling the rule itself.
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

    /// <summary>
    /// For a change to <paramref name="target"/> by an Org Admin (shared or not), or by the Super Admin through the
    /// organisation's users (specs/users.md, task 3). Only the Super Admin may change a shared account (FR-A4), through
    /// a path of its own with <c>org_user:manage</c>, not built yet, which will not call this rule.
    /// </summary>
    /// <exception cref="DemoAccountRestrictedException">The target is a shared account.</exception>
    public static void EnsureOrganisationMayChange(IUserAccount target)
    {
        if (target.IsDemo)
        {
            throw new DemoAccountRestrictedException("Only the Super Admin may change a shared account.");
        }
    }

    /// <summary>
    /// For a change to a role of an organisation that has shared accounts: its copies of the templates stay as they are,
    /// whoever asks, so one visitor cannot take a permission away from everyone who signs in after them. By organisation,
    /// not by account, because a visitor can also add an Org Admin of their own. The organisation's own roles may change.
    /// </summary>
    /// <exception cref="DemoAccountRestrictedException">The role is a template's copy in such an organisation.</exception>
    public static void EnsureMayChangeRole(Authorization.OrganisationRole role, bool organisationHasSharedAccounts)
    {
        if (organisationHasSharedAccounts && role.TemplateRoleId is not null)
        {
            throw new DemoAccountRestrictedException("The built-in roles of a shared test organisation cannot be changed.");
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
