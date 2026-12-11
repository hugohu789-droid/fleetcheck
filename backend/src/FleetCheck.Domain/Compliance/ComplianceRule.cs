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
    // NZTA, "Warrant of Fitness (WoF)": light vehicles (GVM 3,500 kg or less) need a current WoF; the label shows the
    // expiry date. Also the light vehicle inspection changes of 1 November 2026 (9.0): a new vehicle's second WoF is
    // due 4 years after its first registration, and a WoF issued before the change keeps the expiry on its label.
    public static readonly ComplianceRule NzWof = new(
        "nz.wof",
        1,
        ObligationCode.Wof,
        "Warrant of Fitness",
        "WoF",
        "https://www.nzta.govt.nz/vehicles/warrants-and-certificates/warrant-of-fitness/",
        SourcesCheckedOn);

    // NZTA, "Certificate of Fitness (CoF)": heavy vehicles (GVM over 3,500 kg) and light rental vehicles (CoF A) need
    // a CoF instead of a WoF; the certificate shows its expiry date.
    public static readonly ComplianceRule NzCof = new(
        "nz.cof",
        1,
        ObligationCode.Cof,
        "Certificate of Fitness",
        "CoF",
        "https://www.nzta.govt.nz/vehicles/warrants-and-certificates/certificate-of-fitness/",
        SourcesCheckedOn);

    // NZTA, "Vehicle licensing (rego)": a registered vehicle needs a current licence, which has an expiry date.
    public static readonly ComplianceRule NzRego = new(
        "nz.rego",
        1,
        ObligationCode.Rego,
        "Registration",
        "Registration",
        "https://www.nzta.govt.nz/vehicles/licensing-rego/",
        SourcesCheckedOn);

    // NZTA, "Road user charges (RUC)": diesel vehicles and electric vehicles pay RUC; a licence is valid until the
    // odometer reaches the licence's end reading.
    public static readonly ComplianceRule NzRuc = new(
        "nz.ruc",
        1,
        ObligationCode.Ruc,
        "Road user charges",
        "RUC",
        "https://www.nzta.govt.nz/vehicles/road-user-charges/",
        SourcesCheckedOn);

    // Transport for NSW, vehicle registration: a registered vehicle has a registration expiry date (3, 6 or 12 month
    // terms, 9.1). The safety check and heavy vehicle inspection come after Demo v1.
    public static readonly ComplianceRule NswRego = new(
        "au-nsw.rego",
        1,
        ObligationCode.Rego,
        "Registration",
        "Registration",
        "https://www.nsw.gov.au/driving-boating-and-transport/vehicle-registration",
        SourcesCheckedOn);

    /// <summary>The date the source pages were read for the Demo v1 rules.</summary>
    public static DateOnly SourcesCheckedOn => new(2026, 12, 12);

    public static IReadOnlyList<ComplianceRule> All { get; } = [NzWof, NzCof, NzRego, NzRuc, NswRego];

    /// <summary>The rule with this code, or null when there is none (a code stored by a rule that was removed).</summary>
    public static ComplianceRule? Find(string code) => All.FirstOrDefault(r => r.Code == code);
}
