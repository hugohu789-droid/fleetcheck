namespace FleetCheck.Application.Organisations;

// The requests of the Super Admin's organisation endpoints (specs/organisations-and-subscriptions.md, Organisations).
// Every property is nullable so a missing field is refused by the validator, naming it, rather than read as a default.

/// <summary>An address in a request: <c>line1</c>, <c>city</c>, <c>postcode</c> and <c>country</c> required.</summary>
public sealed record AddressRequest
{
    public string? Line1 { get; init; }

    public string? Line2 { get; init; }

    public string? City { get; init; }

    public string? Region { get; init; }

    public string? Postcode { get; init; }

    /// <summary><c>NZ</c> or <c>AU</c>.</summary>
    public string? Country { get; init; }
}

/// <summary>The organisation's primary contact in a request: name and email required.</summary>
public sealed record ContactRequest
{
    public string? Name { get; init; }

    public string? Email { get; init; }

    public string? Phone { get; init; }
}

/// <summary>The organisation's editable fields, as the create and edit requests both carry them.</summary>
public interface IOrganisationFields
{
    string? TradingName { get; }

    string? LegalName { get; }

    /// <summary>Null, blank or 13 digits.</summary>
    string? Nzbn { get; }

    string? GstNumber { get; }

    /// <summary><c>NZ</c> or <c>AU-NSW</c>.</summary>
    string? JurisdictionCode { get; }

    /// <summary><c>Pacific/Auckland</c>, <c>Pacific/Chatham</c> or <c>Australia/Sydney</c>.</summary>
    string? TimeZone { get; }

    /// <summary><c>NZD</c> or <c>AUD</c>.</summary>
    string? Currency { get; }

    string? InternalNotes { get; }

    ContactRequest? PrimaryContact { get; }

    string? BillingEmail { get; }

    AddressRequest? PhysicalAddress { get; }

    /// <summary>Null when the postal address is the physical one.</summary>
    AddressRequest? PostalAddress { get; }
}

/// <summary>The organisation's first Org Admin, in <c>POST /api/platform/organisations</c> (FR-T5).</summary>
public sealed record FirstAdminRequest
{
    public string? Email { get; init; }

    public string? DisplayName { get; init; }
}

/// <summary>The body of <c>POST /api/platform/organisations</c>.</summary>
public sealed record CreateOrganisationRequest : IOrganisationFields
{
    public string? TradingName { get; init; }

    public string? LegalName { get; init; }

    public string? Nzbn { get; init; }

    public string? GstNumber { get; init; }

    public string? JurisdictionCode { get; init; }

    public string? TimeZone { get; init; }

    public string? Currency { get; init; }

    public string? InternalNotes { get; init; }

    public ContactRequest? PrimaryContact { get; init; }

    public string? BillingEmail { get; init; }

    public AddressRequest? PhysicalAddress { get; init; }

    public AddressRequest? PostalAddress { get; init; }

    public FirstAdminRequest? FirstAdmin { get; init; }
}

/// <summary>The body of <c>PUT /api/platform/organisations/{organisationId}</c>.</summary>
public sealed record UpdateOrganisationRequest : IOrganisationFields
{
    public string? TradingName { get; init; }

    public string? LegalName { get; init; }

    public string? Nzbn { get; init; }

    public string? GstNumber { get; init; }

    public string? JurisdictionCode { get; init; }

    public string? TimeZone { get; init; }

    public string? Currency { get; init; }

    public string? InternalNotes { get; init; }

    public ContactRequest? PrimaryContact { get; init; }

    public string? BillingEmail { get; init; }

    public AddressRequest? PhysicalAddress { get; init; }

    public AddressRequest? PostalAddress { get; init; }

    /// <summary>The largest photo its users may add, 1 to 10 MB; left out, it stays as it is.</summary>
    public int? MaxFileSizeMb { get; init; }

    /// <summary>The version read; 409 when the organisation changed since.</summary>
    public uint? RowVersion { get; init; }
}

/// <summary>The body of <c>POST /api/platform/organisations/{organisationId}/status</c>.</summary>
public sealed record ChangeOrganisationStatusRequest
{
    /// <summary><c>trial</c>, <c>active</c>, <c>suspended</c> or <c>cancelled</c>.</summary>
    public string? Status { get; init; }

    /// <summary>Optional, at most 500 characters; recorded in the audit log.</summary>
    public string? Reason { get; init; }

    public uint? RowVersion { get; init; }
}

/// <summary>The query of <c>GET /api/platform/organisations</c>.</summary>
public sealed record ListOrganisationsRequest
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;
    public const int SearchMaxLength = 100;

    /// <summary>The sort fields; <c>-field</c> sorts descending.</summary>
    public static IReadOnlyList<string> SortFields { get; } = ["code", "tradingName", "status", "subscriptionEndDate"];

    /// <summary>The page number, from 1.</summary>
    public int Page { get; init; } = 1;

    /// <summary>Organisations per page, 1 to 100.</summary>
    public int PageSize { get; init; } = DefaultPageSize;

    /// <summary>Part of the code or trading name, without regard to case.</summary>
    public string? Search { get; init; }

    /// <summary><c>trial</c>, <c>active</c>, <c>suspended</c> or <c>cancelled</c>.</summary>
    public string? Status { get; init; }

    /// <summary><c>code</c>, <c>tradingName</c>, <c>status</c> or <c>subscriptionEndDate</c>, each with a leading <c>-</c> for descending.</summary>
    public string Sort { get; init; } = "code";
}
