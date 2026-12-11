namespace FleetCheck.Application.Compliance;

/// <summary>
/// The daily recalculation of due items (FR-C5; specs/compliance-engine.md, Demo v1, Storage and recalculation), so
/// statuses move as days pass. Implemented in Infrastructure; run by the API's recalculation job.
/// </summary>
public interface IComplianceRecalculation
{
    /// <summary>
    /// Every vehicle of every organisation, each organisation inside <see cref="Common.TenantScope"/> for it (SPEC 7.1
    /// rule 4), with today in that organisation's time zone.
    /// </summary>
    Task RunDailyAsync(CancellationToken cancellationToken);

    /// <summary>The current organisation's vehicles only. Throws with no tenant scope.</summary>
    /// <returns>The number of vehicles recalculated.</returns>
    Task<int> RecalculateOrganisationAsync(CancellationToken cancellationToken);
}
