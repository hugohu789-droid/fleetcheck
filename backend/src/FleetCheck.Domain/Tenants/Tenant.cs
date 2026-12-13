using FleetCheck.Domain.Common;

namespace FleetCheck.Domain.Tenants;

/// <summary>An organisation's status (FR-T1). Trial works like active.</summary>
public enum TenantStatus
{
    Trial,
    Active,
    Suspended,
    Cancelled,
}

/// <summary>The organisation's primary contact (FR-T1).</summary>
public sealed record OrganisationContact(string Name, string Email, string? Phone);

/// <summary>A postal or physical address (FR-T1). <c>Country</c> is <c>NZ</c> or <c>AU</c>.</summary>
public sealed record OrganisationAddress(string Line1, string? Line2, string City, string? Region, string Postcode, string Country);

/// <summary>
/// The organisation's editable fields (specs/organisations-and-subscriptions.md, Organisations): what a create or edit
/// sets. Checked and trimmed by the request validators before they get here.
/// </summary>
public sealed record OrganisationDetails(
    string TradingName,
    string LegalName,
    string? Nzbn,
    string? GstNumber,
    string JurisdictionCode,
    string TimeZone,
    string Currency,
    string? InternalNotes,
    OrganisationContact PrimaryContact,
    string BillingEmail,
    OrganisationAddress PhysicalAddress,
    OrganisationAddress? PostalAddress);

/// <summary>An organisation using FleetCheck (SPEC 4.2). Every tenant-owned record belongs to one.</summary>
/// <remarks>
/// The two shared test organisations were written before the organisation fields existed, so the database allows
/// those fields to be empty; every create and edit sets them all (the demo seeder fills in the two at start).
/// </remarks>
public sealed class Tenant : Entity
{
    // Columns are text; lengths are checked by the request validators, not by the database (docs/database.md).
    public const int NameMaxLength = 200;

    /// <summary>The largest photo an organisation may be allowed, in MB; the server takes no more (specs/maintenance-and-usage.md, task 3).</summary>
    public const int MaxFileSizeMbLimit = 10;

    /// <summary>The time zone of both shared test organisations, and the default (specs/compliance-engine.md, Demo v1).</summary>
    public const string DefaultTimeZone = "Pacific/Auckland";

    /// <summary>A bare organisation, as the demo seeder writes it before its details are filled in.</summary>
    /// <param name="timeZone">An IANA time zone name; the organisation's "today" is the date there.</param>
    /// <exception cref="ArgumentException">The name is empty or the time zone is not known.</exception>
    public Tenant(string name, string timeZone = DefaultTimeZone)
    {
        Name = ValidName(name);
        TimeZone = ValidTimeZone(timeZone);
        Status = TenantStatus.Active;
    }

    /// <summary>A new organisation, created by the Super Admin in trial (FR-T1, FR-T5).</summary>
    /// <exception cref="ArgumentException">The trading name is empty or the time zone is not known.</exception>
    public Tenant(OrganisationDetails details)
        : this(details.TradingName, details.TimeZone)
    {
        Status = TenantStatus.Trial;
        Apply(details);
    }

    // For EF Core, which sets the stored values.
    private Tenant()
    {
        Name = string.Empty;
    }

    /// <summary>The readable code, <c>FC-0001</c>: given by the database when the row is written (FR-T1).</summary>
    /// <remarks>Null until then, so EF Core leaves it to the database's default instead of writing it.</remarks>
    public string Code { get; private set; } = null!;

    /// <summary>The trading name, the name shown everywhere (stored in the <c>name</c> column).</summary>
    public string Name { get; private set; }

    /// <summary>IANA name, e.g. <c>Pacific/Auckland</c>: "today" for the organisation's due items is the date there.</summary>
    public string TimeZone { get; private set; } = DefaultTimeZone;

    public TenantStatus Status { get; private set; }

    /// <summary>
    /// Why the status was last changed, if the Super Admin said: kept on the row so the audit log records it with
    /// the status change (specs/organisations-and-subscriptions.md, Organisations).
    /// </summary>
    public string? StatusReason { get; private set; }

    public string? LegalName { get; private set; }

    public string? Nzbn { get; private set; }

    public string? GstNumber { get; private set; }

    /// <summary>A country or state of the jurisdiction tree (FR-J1): <c>NZ</c> or <c>AU-NSW</c>.</summary>
    public string? JurisdictionCode { get; private set; }

    public string? Currency { get; private set; }

    /// <summary>The largest photo its users may add, in MB: 1 until the Super Admin changes it.</summary>
    public int MaxFileSizeMb { get; private set; } = 1;

    /// <summary>Notes only the Super Admin sees.</summary>
    public string? InternalNotes { get; private set; }

    public OrganisationContact? PrimaryContact { get; private set; }

    public string? BillingEmail { get; private set; }

    public OrganisationAddress? PhysicalAddress { get; private set; }

    /// <summary>Null when the postal address is the physical one.</summary>
    public OrganisationAddress? PostalAddress { get; private set; }

    /// <summary>Whether the organisation's users may sign in and refresh (FR-T1): trial works like active.</summary>
    public static bool IsOpen(TenantStatus status) => status is TenantStatus.Trial or TenantStatus.Active;

    /// <summary>Replaces the editable fields (FR-T1). Code and status are not among them.</summary>
    /// <exception cref="ArgumentException">The trading name is empty or the time zone is not known.</exception>
    public void Update(OrganisationDetails details)
    {
        Name = ValidName(details.TradingName);
        TimeZone = ValidTimeZone(details.TimeZone);
        Apply(details);
    }

    /// <summary>Sets the size limit of a photo. Files already kept stay when it goes down.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Not 1 to <see cref="MaxFileSizeMbLimit"/>.</exception>
    public void LimitFileSize(int megabytes) =>
        MaxFileSizeMb = megabytes is >= 1 and <= MaxFileSizeMbLimit ? megabytes : throw new ArgumentOutOfRangeException(nameof(megabytes));

    /// <summary>Sets the status (FR-T1): any status from any other, but not the one it already has.</summary>
    /// <param name="reason">Trimmed by the caller; null when none was given.</param>
    /// <exception cref="InvalidOperationException">The organisation already has this status.</exception>
    public void ChangeStatus(TenantStatus status, string? reason)
    {
        if (status == Status)
        {
            throw new InvalidOperationException($"The organisation is already {status}.");
        }

        Status = status;
        StatusReason = reason;
    }

    private void Apply(OrganisationDetails details)
    {
        LegalName = details.LegalName;
        Nzbn = details.Nzbn;
        GstNumber = details.GstNumber;
        JurisdictionCode = details.JurisdictionCode;
        Currency = details.Currency;
        InternalNotes = details.InternalNotes;
        PrimaryContact = details.PrimaryContact;
        BillingEmail = details.BillingEmail;
        PhysicalAddress = details.PhysicalAddress;
        PostalAddress = details.PostalAddress;
    }

    private static string ValidTimeZone(string timeZone)
    {
        // Converting between IANA and Windows names would accept "New Zealand Standard Time"; only IANA names are kept.
        if (string.IsNullOrWhiteSpace(timeZone)
            || !TimeZoneInfo.TryFindSystemTimeZoneById(timeZone, out var zone)
            || !zone.HasIanaId)
        {
            throw new ArgumentException($"Unknown time zone {timeZone}.", nameof(timeZone));
        }

        return timeZone;
    }

    private static string ValidName(string name)
    {
        var trimmed = name?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            throw new ArgumentException("An organisation needs a name.", nameof(name));
        }

        if (trimmed.Length > NameMaxLength)
        {
            throw new ArgumentException($"An organisation name can have at most {NameMaxLength} characters.", nameof(name));
        }

        return trimmed;
    }
}
