using FleetCheck.Domain.Common;
using FleetCheck.Domain.Vehicles;

namespace FleetCheck.Domain.Compliance;

/// <summary>
/// A stored due item of a vehicle (specs/compliance-engine.md, Demo v1, Storage and recalculation): the engine's
/// result, kept so that lists can filter and sort in the database. One per vehicle and obligation.
/// </summary>
/// <remarks>
/// Calculated, never entered: a recalculation replaces a vehicle's items with the engine's new result (FR-C5). The
/// records the result comes from are not changed (FR-C4a). Its status depends on the date, so the daily job
/// recalculates every vehicle.
/// </remarks>
public sealed class DueItem : Entity, ITenantOwned
{
    public DueItem(Guid vehicleId, DueItemResult result)
    {
        VehicleId = vehicleId;
        ObligationCode = result.Rule.Obligation;
        RuleCode = result.Rule.Code;
        Reason = result.Reason;
        Apply(result);
    }

    // For EF Core, which sets the stored values.
    private DueItem()
    {
        RuleCode = Reason = string.Empty;
    }

    public Guid TenantId { get; private set; }

    public Guid VehicleId { get; private set; }

    public ObligationCode ObligationCode { get; private set; }

    /// <summary>The rule's code (<see cref="ComplianceRule.Code"/>); its name and source are read from the rule.</summary>
    public string RuleCode { get; private set; }

    public int RuleVersion { get; private set; }

    public DueItemStatus Status { get; private set; }

    public DateOnly? DueDate { get; private set; }

    public int? DueOdometerKm { get; private set; }

    public string Reason { get; private set; }

    public string? MissingFact { get; private set; }

    /// <summary>Takes a new result for the same obligation.</summary>
    /// <exception cref="ArgumentException">The result is for another obligation.</exception>
    public void Apply(DueItemResult result)
    {
        if (result.Rule.Obligation != ObligationCode)
        {
            throw new ArgumentException("A due item keeps its obligation.", nameof(result));
        }

        RuleCode = result.Rule.Code;
        RuleVersion = result.Rule.Version;
        Status = result.Status;
        DueDate = result.DueDate;
        DueOdometerKm = result.DueOdometerKm;
        Reason = result.Reason;
        MissingFact = result.MissingFact;
    }
}
