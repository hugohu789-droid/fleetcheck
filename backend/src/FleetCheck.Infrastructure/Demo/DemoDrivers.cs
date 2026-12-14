using FleetCheck.Application.Demo;

namespace FleetCheck.Infrastructure.Demo;

/// <summary>
/// The drivers of the two shared test organisations and the vehicles they have and had (specs/demo-data.md, Data). In
/// each, one is linked to the shared Organisation User, so a visitor sees what an assigned vehicle changes, and in Kauri
/// Freight one to the shared Driver, who sees only that vehicle; one
/// has a licence due soon and one an expired licence. Names are
/// made up; days are counted back from the day of the seed.
/// </summary>
internal static class DemoDrivers
{
    /// <param name="UserEmail">The shared account the driver is linked to, or null.</param>
    /// <param name="LicenceExpiresInDays">Counted from the day of the seed; null when not given.</param>
    public sealed record Seed(string Name, string? UserEmail, IReadOnlyList<AssignmentSeed> Assignments, int? LicenceExpiresInDays = null);

    /// <param name="EndedDaysAgo">Null while current.</param>
    public sealed record AssignmentSeed(string Plate, int StartedDaysAgo, int? EndedDaysAgo = null);

    public static IReadOnlyList<Seed> For(string organisation) => organisation switch
    {
        // Oscar has the van whose WoF is overdue, so the walkthrough's new record can be added as the Organisation User.
        DemoAccounts.OrganisationA =>
        [
            new("Oscar User", "orguser.a@demo.fleetcheck.test", [new("KFT215", 120), new("KFT202", 200, 121)]),
            new("Mia Tane", null, [new("KFT101", 300)], LicenceExpiresInDays: 30),
            new("Jack Driver", "driver.a@demo.fleetcheck.test", [new("KFT202", 120), new("KFT215", 400, 121)], LicenceExpiresInDays: 400),
            new("Ruby Singh", null, [new("KFT404", 30)], LicenceExpiresInDays: -12),
        ],
        DemoAccounts.OrganisationB =>
        [
            new("Ben User", "orguser.b@demo.fleetcheck.test", [new("HBR410", 90), new("HBR300", 300, 25)]),
            new("Grace Lee", null, [new("NSW7AB", 150)], LicenceExpiresInDays: 45),
            new("Tom Baker", null, [new("HBR520", 60), new("HBR410", 250, 91)], LicenceExpiresInDays: -5),
        ],
        _ => [],
    };
}
