using FleetCheck.Application.Authorization;

namespace FleetCheck.Application.Demo;

/// <summary>One seeded demo account (FR-A4).</summary>
/// <param name="Organisation">The name of its demo organisation.</param>
public sealed record DemoAccount(string Email, string DisplayName, string RoleCode, string Organisation);

/// <summary>
/// The demo organisations and accounts (FR-A4): organisations A and B with an Org Admin and an Org User
/// each, and a driver in A, who reaches only the vehicles assigned to them. No platform user is seeded with a password (FR-A4): the Super Admin is FleetAdmin, created from secrets, and
/// the old public Super Admin is disabled at start-up (DemoSuperAdminRetirement). DEMO ONLY: the user names and the password are public by design (the login page
/// shows them in demo mode), so these accounts may not change their password or delete organisations or
/// users (Domain, DemoAccountRules). Seeded by the demo seeder when demo mode is on, never by a migration
/// (docs/database.md, Seed data).
/// </summary>
public static class DemoAccounts
{
    /// <summary>The one password of every demo account. Public, not a secret.</summary>
    public const string Password = "FleetCheck-demo-2026";

    /// <summary>
    /// The reserved test domain of the shared accounts (SPEC FR-A4). Public, so FleetAdmin's email may not be on it
    /// (a shared Org Admin may later give users emails here, FR-A4).
    /// </summary>
    public const string Domain = "demo.fleetcheck.test";

    public const string OrganisationA = "Kauri Freight";
    public const string OrganisationB = "Harbour Rentals";

    // .test is reserved for testing (RFC 2606), so no real mailbox can have these addresses. The login page
    // lists them in this order and starts with the first (SPEC 2.2: the Org Admin of organisation A);
    // DemoSeedingTests checks the order the endpoint returns.
    public static IReadOnlyList<DemoAccount> All { get; } =
    [
        new("orgadmin.a@demo.fleetcheck.test", "Olivia Admin", SystemRoles.OrgAdmin, OrganisationA),
        new("orguser.a@demo.fleetcheck.test", "Oscar User", SystemRoles.OrgUser, OrganisationA),
        new("driver.a@demo.fleetcheck.test", "Jack Driver", SystemRoles.Driver, OrganisationA),
        new("orgadmin.b@demo.fleetcheck.test", "Bella Admin", SystemRoles.OrgAdmin, OrganisationB),
        new("orguser.b@demo.fleetcheck.test", "Ben User", SystemRoles.OrgUser, OrganisationB),
    ];
}
