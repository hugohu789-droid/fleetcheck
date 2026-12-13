namespace FleetCheck.Application.Organisations;

/// <summary>One row of <c>GET /api/platform/organisations</c>.</summary>
/// <param name="Status"><c>trial</c>, <c>active</c>, <c>suspended</c> or <c>cancelled</c>.</param>
/// <param name="JurisdictionCode">Null only for an organisation written before the field existed whose details are not filled in yet.</param>
/// <param name="ActiveUserCount">The organisation's active users.</param>
/// <param name="UserLimit">Null: no subscription yet, so no limit (until subscriptions are built).</param>
/// <param name="SubscriptionEndDate">Null: no subscription yet, or one that does not end.</param>
public sealed record OrganisationSummaryResponse(
    Guid Id,
    string Code,
    string TradingName,
    string Status,
    string? JurisdictionCode,
    int ActiveUserCount,
    int? UserLimit,
    DateOnly? SubscriptionEndDate);

public sealed record AddressResponse(string Line1, string? Line2, string City, string? Region, string Postcode, string Country);

public sealed record ContactResponse(string Name, string Email, string? Phone);

/// <summary>
/// <c>GET /api/platform/organisations/{organisationId}</c>. The details are null only for an organisation written
/// before they existed and not filled in yet; every create and edit sets the required ones.
/// </summary>
/// <param name="PostalAddress">Null when the postal address is the physical one.</param>
/// <param name="MaxFileSizeMb">The largest photo its users may add, in MB.</param>
/// <param name="RowVersion">Send it back with an edit or a status change.</param>
public sealed record OrganisationResponse(
    Guid Id,
    string Code,
    string TradingName,
    string? LegalName,
    string? Nzbn,
    string? GstNumber,
    string? JurisdictionCode,
    string TimeZone,
    string? Currency,
    string Status,
    string? InternalNotes,
    ContactResponse? PrimaryContact,
    string? BillingEmail,
    AddressResponse? PhysicalAddress,
    AddressResponse? PostalAddress,
    int MaxFileSizeMb,
    uint RowVersion);

/// <summary>The first Org Admin, with the temporary password, shown once (FR-T5).</summary>
public sealed record FirstAdminResponse(Guid Id, string Email, string DisplayName, string TemporaryPassword);

/// <summary>201 of <c>POST /api/platform/organisations</c>.</summary>
public sealed record CreatedOrganisationResponse(OrganisationResponse Organisation, FirstAdminResponse FirstAdmin);
