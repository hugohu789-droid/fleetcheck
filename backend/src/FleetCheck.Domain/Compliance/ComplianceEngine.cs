using System.Globalization;
using FleetCheck.Domain.Vehicles;

namespace FleetCheck.Domain.Compliance;

/// <summary>The status of one due item (FR-C3). <c>not_applicable</c> items are not produced (Demo v1).</summary>
public enum DueItemStatus
{
    Ok,
    DueSoon,
    Overdue,
    MissingData,
}

/// <summary>A vehicle's compliance status (FR-C3): the worst of its due items (specs/compliance-engine.md, Demo v1).</summary>
public enum ComplianceStatus
{
    Ok,
    DueSoon,
    Overdue,
    Unknown,
}

/// <summary>The facts of a vehicle the Demo v1 rules read.</summary>
public sealed record VehicleFacts(
    string JurisdictionCode,
    VehicleUse Use,
    int GvmKg,
    FuelType FuelType,
    DateOnly? FirstRegisteredNz,
    DateOnly? FirstRegisteredAnywhere)
{
    public static VehicleFacts Of(Vehicle vehicle) =>
        new(vehicle.JurisdictionCode, vehicle.Use, vehicle.GvmKg, vehicle.FuelType, vehicle.FirstRegisteredNz, vehicle.FirstRegisteredAnywhere);

    /// <summary>
    /// The first registration a WoF interval counts from: the first registration anywhere, here or overseas (NZTA, WoF
    /// page); the NZ date only when that is not known (Hugo, 2026-12-11).
    /// </summary>
    public DateOnly? FirstRegistered => FirstRegisteredAnywhere ?? FirstRegisteredNz;
}

/// <summary>A compliance record as the engine reads it.</summary>
/// <param name="Failed">A failed inspection: it gives no date, so it is never the record that counts.</param>
public sealed record RecordFacts(
    ObligationCode Obligation, DateOnly IssuedOn, DateOnly? ExpiryDate, int? EndOdometerKm, string? CertificateNumber, bool Failed = false)
{
    public static RecordFacts Of(ComplianceRecord record) =>
        new(record.ObligationCode, record.IssuedOn, record.ExpiryDate, record.EndOdometerKm, record.CertificateNumber, record.Result == InspectionResult.Failed);
}

/// <summary>
/// One due item (FR-C2): what is due, by when or at what reading, why, and from which rule. A date and a distance are
/// separate limits and are never compared with each other (FR-C3a).
/// </summary>
/// <param name="MissingFact">For <see cref="DueItemStatus.MissingData"/>: the fact to enter; otherwise null.</param>
public sealed record DueItemResult(
    ComplianceRule Rule,
    DueItemStatus Status,
    DateOnly? DueDate,
    int? DueOdometerKm,
    string Reason,
    string? MissingFact);

/// <summary>
/// The compliance engine of Demo v1 (specs/compliance-engine.md, Demo v1): a pure function of the vehicle's facts, its
/// records, its latest odometer reading and today's date. No clock, database, HTTP or logging (CLAUDE.md).
/// </summary>
public static class ComplianceEngine
{
    /// <summary>A light vehicle has a GVM of 3,500 kg or less (Demo v1, Rules).</summary>
    public const int LightVehicleMaxGvmKg = 3_500;

    /// <summary>Fixed thresholds in Demo v1 (FR-C3; organisation thresholds come later).</summary>
    public const int DueSoonDays = 30;

    public const int DueSoonKm = 1_000;

    /// <summary>
    /// The light vehicle inspection changes take effect on this date (9.0): a light vehicle first registered (here or
    /// overseas, <see cref="VehicleFacts.FirstRegistered"/>) on or after it, with no WoF record, has its second WoF due 4
    /// years after first registration.
    /// </summary>
    public static readonly DateOnly NewVehicleWofRuleFrom = new(2026, 11, 1);

    public const int NewVehicleWofYears = 4;

    /// <summary>An electric vehicle of this GVM or less pays no RUC (NZTA, About RUC: very light electric vehicles).</summary>
    public const int VeryLightElectricMaxGvmKg = 1_000;

    /// <summary>The due items of one vehicle; a rule that does not apply gives none.</summary>
    /// <param name="records">
    /// The vehicle's records, in the order they were entered. For each obligation the record with the latest issue
    /// date counts; of records issued the same day, the one entered last.
    /// </param>
    /// <param name="latestReadingKm">The latest odometer reading, or null when the vehicle has none.</param>
    /// <param name="today">The organisation's date (IBusinessDate).</param>
    public static IReadOnlyList<DueItemResult> Evaluate(
        VehicleFacts vehicle, IReadOnlyList<RecordFacts> records, int? latestReadingKm, DateOnly today)
    {
        var items = new List<DueItemResult>();
        var light = vehicle.GvmKg <= LightVehicleMaxGvmKg;

        if (vehicle.JurisdictionCode == Jurisdictions.NewSouthWales)
        {
            items.Add(ByExpiry(ComplianceRules.NswRego, Latest(records, ObligationCode.Rego), today, "registration expiry date"));
            return items;
        }

        items.Add(ByExpiry(ComplianceRules.NzRego, Latest(records, ObligationCode.Rego), today, "registration expiry date"));

        // A light rental needs a CoF A, which replaces the WoF (FR-C6's own example, declared here rather than
        // inferred); a heavy vehicle needs a CoF. Every other light vehicle needs a WoF.
        if (light && vehicle.Use != VehicleUse.Rental)
        {
            items.Add(Wof(vehicle, Latest(records, ObligationCode.Wof), today));
        }
        else
        {
            items.Add(ByExpiry(ComplianceRules.NzCof, Latest(records, ObligationCode.Cof), today, "last CoF expiry date"));
        }

        if (PaysRuc(vehicle))
        {
            items.Add(Ruc(Latest(records, ObligationCode.Ruc), latestReadingKm));
        }

        return items;
    }

    /// <summary>
    /// NZTA, About RUC (checked 2026-12-11; Hugo, 2026-12-11): every diesel vehicle; an electric vehicle over 1,000 kg
    /// and up to 3,500 kg (very light and heavy electric vehicles pay none); any other vehicle over 3,500 kg GVM.
    /// </summary>
    /// <remarks>
    /// Plug-in petrol hybrids pay RUC too, but the fuel types cannot tell them from other hybrids, so a light hybrid
    /// pays none here (docs/iterations.md, known issues). Light vehicles on another untaxed fuel likewise.
    /// </remarks>
    public static bool PaysRuc(VehicleFacts vehicle) => vehicle.FuelType switch
    {
        FuelType.Diesel => true,
        FuelType.Electric => vehicle.GvmKg is > VeryLightElectricMaxGvmKg and <= LightVehicleMaxGvmKg,
        _ => vehicle.GvmKg > LightVehicleMaxGvmKg,
    };

    /// <summary>The worst due item wins: overdue, then due soon, then unknown (missing data), then ok. None: ok.</summary>
    public static ComplianceStatus VehicleStatus(IEnumerable<DueItemStatus> items)
    {
        var statuses = items.ToList();
        if (statuses.Contains(DueItemStatus.Overdue))
        {
            return ComplianceStatus.Overdue;
        }

        if (statuses.Contains(DueItemStatus.DueSoon))
        {
            return ComplianceStatus.DueSoon;
        }

        return statuses.Contains(DueItemStatus.MissingData) ? ComplianceStatus.Unknown : ComplianceStatus.Ok;
    }

    /// <summary>Not road legal (FR-V7): an overdue registration, WoF or CoF. Overdue RUC is not in this list.</summary>
    public static bool NotRoadLegal(IEnumerable<(ObligationCode Obligation, DueItemStatus Status)> items) =>
        items.Any(i => i.Status == DueItemStatus.Overdue && IsCritical(i.Obligation));

    /// <summary>The obligations whose being overdue makes a vehicle not road legal (FR-V7).</summary>
    public static bool IsCritical(ObligationCode obligation) =>
        obligation is ObligationCode.Rego or ObligationCode.Wof or ObligationCode.Cof;

    /// <summary>
    /// Overdue the day after the due date: the expiry day itself is still valid. Due soon from 30 days before, that
    /// day included.
    /// </summary>
    public static DueItemStatus DateStatus(DateOnly dueDate, DateOnly today)
    {
        if (today > dueDate)
        {
            return DueItemStatus.Overdue;
        }

        return dueDate <= today.AddDays(DueSoonDays) ? DueItemStatus.DueSoon : DueItemStatus.Ok;
    }

    /// <summary>Overdue at or above the end reading; due soon within 1,000 km of it, 1,000 included.</summary>
    public static DueItemStatus DistanceStatus(int dueOdometerKm, int readingKm)
    {
        if (readingKm >= dueOdometerKm)
        {
            return DueItemStatus.Overdue;
        }

        return readingKm >= dueOdometerKm - DueSoonKm ? DueItemStatus.DueSoon : DueItemStatus.Ok;
    }

    private static DueItemResult Wof(VehicleFacts vehicle, RecordFacts? record, DateOnly today)
    {
        if (record is not null)
        {
            return ByExpiry(ComplianceRules.NzWof, record, today, "last WoF expiry date");
        }

        // 9.0, WoF for a new vehicle: first registered (here or overseas) on or after 1 November 2026, second WoF 4
        // years later. Only when no record gives a date (FR-C4a).
        if (vehicle.FirstRegistered is { } registered && registered >= NewVehicleWofRuleFrom)
        {
            var due = registered.AddYears(NewVehicleWofYears);
            return new DueItemResult(
                ComplianceRules.NzWof,
                DateStatus(due, today),
                due,
                null,
                $"Second WoF is due on {Format(due)}, {NewVehicleWofYears} years after first registration on {Format(registered)} "
                + "(light vehicle inspection changes from 1 November 2026).",
                null);
        }

        return Missing(ComplianceRules.NzWof, "last WoF expiry date");
    }

    private static DueItemResult ByExpiry(ComplianceRule rule, RecordFacts? record, DateOnly today, string missingFact)
    {
        // Not null: the record's own rule (ComplianceRecord) requires an expiry date for everything but RUC.
        if (record?.ExpiryDate is not { } expiry)
        {
            return Missing(rule, missingFact);
        }

        // FR-C4a: the printed expiry is the due date until a newer record replaces it; never recalculated.
        // The expiry day itself is still valid, so only the day after says "expired".
        var status = DateStatus(expiry, today);
        var verb = status == DueItemStatus.Overdue ? "expired" : "expires";
        return new DueItemResult(
            rule,
            status,
            expiry,
            null,
            $"{rule.ShortName} {verb} on {Format(expiry)} ({RecordName(rule, record)}, issued {Format(record.IssuedOn)}).",
            null);
    }

    private static DueItemResult Ruc(RecordFacts? record, int? latestReadingKm)
    {
        var rule = ComplianceRules.NzRuc;
        if (record?.EndOdometerKm is not { } endKm)
        {
            return Missing(rule, "RUC licence end reading");
        }

        var licence = $"RUC licence ends at {Km(endKm)} ({RecordName(rule, record)}, issued {Format(record.IssuedOn)})";
        if (latestReadingKm is not { } readingKm)
        {
            // The end reading is known, so it is kept as the limit; only the status waits for a reading.
            return new DueItemResult(rule, DueItemStatus.MissingData, null, endKm, $"{licence}; no odometer reading yet.", "odometer reading");
        }

        return new DueItemResult(rule, DistanceStatus(endKm, readingKm), null, endKm, $"{licence}; latest reading {Km(readingKm)}.", null);
    }

    private static DueItemResult Missing(ComplianceRule rule, string missingFact) =>
        new(rule, DueItemStatus.MissingData, null, null, $"No {rule.ShortName} record: enter the {missingFact}.", missingFact);

    private static RecordFacts? Latest(IReadOnlyList<RecordFacts> records, ObligationCode obligation)
    {
        RecordFacts? latest = null;

        // A failed inspection leaves the earlier record's printed expiry as it stands (FR-C4a; "Vehicle log", task 1).
        foreach (var record in records.Where(r => r.Obligation == obligation && !r.Failed))
        {
            // >= so that, of records issued the same day, the one entered last counts.
            if (latest is null || record.IssuedOn >= latest.IssuedOn)
            {
                latest = record;
            }
        }

        return latest;
    }

    private static string RecordName(ComplianceRule rule, RecordFacts record) =>
        record.CertificateNumber is { } number ? $"{rule.ShortName} record {number}" : $"{rule.ShortName} record";

    /// <summary>A date as reasons and to-do titles write it: "5 January 2027".</summary>
    internal static string Format(DateOnly date) => date.ToString("d MMMM yyyy", CultureInfo.InvariantCulture);

    private static string Km(int km) => km.ToString("N0", CultureInfo.InvariantCulture) + " km";
}
