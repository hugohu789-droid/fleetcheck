using FleetCheck.Domain.Vehicles;

namespace FleetCheck.Domain.Compliance;

/// <summary>
/// One rule of a rule pack (FR-C1, FR-C2): the obligation it produces a due item for, and the source it is based on
/// (CLAUDE.md, Compliance engine: every rule cites its source with the date checked).
/// </summary>
/// <param name="Code">Stable code, stored on each due item, e.g. <c>nz.wof</c>.</param>
/// <param name="Version">Bumped when the rule's logic changes (FR-C4); Demo v1 has version 1 of each.</param>
/// <param name="ShortName">Used in reasons: "WoF", "CoF", "Registration", "RUC".</param>
public sealed record ComplianceRule(
    string Code,
    int Version,
    ObligationCode Obligation,
    string ObligationName,
    string ShortName,
    string SourceUrl,
    DateOnly SourceCheckedOn);

/// <summary>
/// The Demo v1 rules (specs/compliance-engine.md, Demo v1, Rules). Every due date comes from a record's printed expiry
/// (FR-C4a), except a new NZ light vehicle's second WoF, which comes from its first registration date (9.0).
/// </summary>
/// <remarks>
/// Sources: each must be checked against the page before real use (9.0, 9.1). The dates below are when the page was
/// last read for this rule; the tests cite the same pages.
/// </remarks>
public static class ComplianceRules
{
    // NZTA, "Warrant of fitness": the WoF label shows its expiry date, and how often a vehicle needs a WoF depends on
    // its first registration date, here or overseas; new vehicles 4 years after first registration. NZTA, "Changes to
    // light vehicle inspections" (https://www.nzta.govt.nz/projects-and-consultations/have-your-say/past-consultations/
    // considering-changes-to-light-vehicle-inspections/changes-to-light-vehicle-inspections): from 1 November 2026,
    // a vehicle's current expiry date stays the same and the new frequencies apply at the next inspection.
    public static readonly ComplianceRule NzWof = new(
        "nz.wof",
        1,
        ObligationCode.Wof,
        "Warrant of Fitness",
        "WoF",
        "https://www.nzta.govt.nz/vehicles/warrants-and-certificates/warrant-of-fitness",
        SourcesCheckedOn);

    // NZTA, "Certificate of fitness": heavy vehicles and rental vehicles need a CoF, and a vehicle with a CoF needs no
    // WoF; the label shows the expiry month and the full expiry date is on its back.
    public static readonly ComplianceRule NzCof = new(
        "nz.cof",
        1,
        ObligationCode.Cof,
        "Certificate of Fitness",
        "CoF",
        "https://www.nzta.govt.nz/vehicles/warrants-and-certificates/certificate-of-fitness",
        SourcesCheckedOn);

    // NZTA, "Getting your vehicle licence (rego)": most vehicles must always be licensed to use the road, and the
    // licence label shows the date the licence expires.
    public static readonly ComplianceRule NzRego = new(
        "nz.rego",
        1,
        ObligationCode.Rego,
        "Registration",
        "Registration",
        "https://www.nzta.govt.nz/vehicles/licensing-rego/getting-your-vehicle-licence-rego",
        SourcesCheckedOn);

    // NZTA, "About RUC": who pays (ComplianceEngine.PaysRuc); a distance licence is bought in 1,000 km units ahead of
    // travel, and its label shows the furthest distance the vehicle can travel on it, checked against the odometer.
    public static readonly ComplianceRule NzRuc = new(
        "nz.ruc",
        1,
        ObligationCode.Ruc,
        "Road user charges",
        "RUC",
        "https://www.nzta.govt.nz/vehicles/road-user-charges/about-ruc",
        SourcesCheckedOn);

    // NSW Government, "Renewing vehicle registration": registration is renewed before it is due (short terms of 3 or 6
    // months for some vehicles) and a vehicle must not be driven without current registration. The safety check and
    // heavy vehicle inspection come after Demo v1.
    public static readonly ComplianceRule NswRego = new(
        "au-nsw.rego",
        1,
        ObligationCode.Rego,
        "Registration",
        "Registration",
        "https://www.nsw.gov.au/driving-boating-and-transport/driving-nsw/vehicle-registration/renewing-vehicle-registration",
        SourcesCheckedOn);

    /// <summary>The date the source pages were read for the Demo v1 rules.</summary>
    public static DateOnly SourcesCheckedOn => new(2026, 12, 11);

    public static IReadOnlyList<ComplianceRule> All { get; } = [NzWof, NzCof, NzRego, NzRuc, NswRego];

    /// <summary>The rule with this code, or null when there is none (a code stored by a rule that was removed).</summary>
    public static ComplianceRule? Find(string code) => All.FirstOrDefault(r => r.Code == code);
}
