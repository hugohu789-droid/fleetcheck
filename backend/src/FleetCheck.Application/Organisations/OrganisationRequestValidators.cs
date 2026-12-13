using FleetCheck.Application.Vehicles;
using FleetCheck.Domain.Tenants;
using FleetCheck.Domain.Users;
using FluentValidation;

namespace FleetCheck.Application.Organisations;

/// <summary>
/// The choices and lengths of specs/organisations-and-subscriptions.md (Organisations: choices in the demo release,
/// required fields and lengths). Text is checked trimmed; the codes are not trimmed and must match exactly.
/// </summary>
public static class OrganisationRules
{
    public const int NameMaxLength = Tenant.NameMaxLength;
    public const int NzbnLength = 13;
    public const int GstNumberMaxLength = 20;
    public const int InternalNotesMaxLength = 2000;
    public const int ContactNameMaxLength = 200;
    public const int PhoneMaxLength = 30;
    public const int AddressLineMaxLength = 100;
    public const int PostcodeMaxLength = 10;
    public const int ReasonMaxLength = 500;

    public static IReadOnlyList<string> TimeZones { get; } = ["Pacific/Auckland", "Pacific/Chatham", "Australia/Sydney"];

    public static IReadOnlyList<string> Currencies { get; } = ["NZD", "AUD"];

    public static IReadOnlyList<string> Countries { get; } = ["NZ", "AU"];

    /// <summary>The country a jurisdiction is in: the physical address must be there.</summary>
    public static string CountryOf(string jurisdictionCode) => jurisdictionCode.Split('-')[0];

    /// <summary>Trimmed; blank is null.</summary>
    public static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>The shape the users' emails have (<see cref="UserFields.Email"/>): one '@' with text on both sides, at most 254 characters.</summary>
    public static bool IsEmail(string? value)
    {
        var email = Clean(value);
        if (email is null || email.Length > UserFields.EmailMaxLength || email.Any(char.IsWhiteSpace))
        {
            return false;
        }

        var at = email.IndexOf('@', StringComparison.Ordinal);
        return at > 0 && at == email.LastIndexOf('@') && at < email.Length - 1;
    }

    /// <summary>Text of one line: no control characters (NUL would fail the save; the others have no place there).</summary>
    public static bool IsLine(string? value) => value is null || UserFields.IsPlainText(value);

    /// <summary>Free text: line breaks and tabs allowed, other control characters not.</summary>
    public static bool IsNotes(string? value) =>
        value is null || UserFields.IsPlainText(value.Replace('\n', ' ').Replace('\r', ' ').Replace('\t', ' '));
}

/// <summary>An address's fields (Organisations: required fields and lengths).</summary>
public sealed class AddressRequestValidator : AbstractValidator<AddressRequest>
{
    public AddressRequestValidator()
    {
        RuleFor(a => a.Line1).Must(v => Length(v) is >= 1 and <= OrganisationRules.AddressLineMaxLength && OrganisationRules.IsLine(v))
            .WithMessage($"Line 1 has 1 to {OrganisationRules.AddressLineMaxLength} characters.");
        RuleFor(a => a.Line2).Must(v => Length(v) <= OrganisationRules.AddressLineMaxLength && OrganisationRules.IsLine(v))
            .WithMessage($"Line 2 has at most {OrganisationRules.AddressLineMaxLength} characters.");
        RuleFor(a => a.City).Must(v => Length(v) is >= 1 and <= OrganisationRules.AddressLineMaxLength && OrganisationRules.IsLine(v))
            .WithMessage($"A city has 1 to {OrganisationRules.AddressLineMaxLength} characters.");
        RuleFor(a => a.Region).Must(v => Length(v) <= OrganisationRules.AddressLineMaxLength && OrganisationRules.IsLine(v))
            .WithMessage($"A region has at most {OrganisationRules.AddressLineMaxLength} characters.");
        RuleFor(a => a.Postcode).Must(v => Length(v) is >= 1 and <= OrganisationRules.PostcodeMaxLength && OrganisationRules.IsLine(v))
            .WithMessage($"A postcode has 1 to {OrganisationRules.PostcodeMaxLength} characters.");
        RuleFor(a => a.Country).Must(c => c is not null && OrganisationRules.Countries.Contains(c))
            .WithMessage($"Use one of: {string.Join(", ", OrganisationRules.Countries)}.");
    }

    private static int Length(string? value) => OrganisationRules.Clean(value)?.Length ?? 0;
}

/// <summary>The organisation's editable fields, as create and edit both check them.</summary>
public sealed class OrganisationFieldsValidator : AbstractValidator<IOrganisationFields>
{
    public OrganisationFieldsValidator()
    {
        RuleFor(r => r.TradingName).Must(v => Length(v) is >= 1 and <= OrganisationRules.NameMaxLength && OrganisationRules.IsLine(v))
            .WithMessage($"A trading name has 1 to {OrganisationRules.NameMaxLength} characters.");
        RuleFor(r => r.LegalName).Must(v => Length(v) is >= 1 and <= OrganisationRules.NameMaxLength && OrganisationRules.IsLine(v))
            .WithMessage($"A legal name has 1 to {OrganisationRules.NameMaxLength} characters.");
        RuleFor(r => r.Nzbn).Must(v => OrganisationRules.Clean(v) is null or { Length: OrganisationRules.NzbnLength } && (OrganisationRules.Clean(v)?.All(char.IsAsciiDigit) ?? true))
            .WithMessage($"An NZBN has {OrganisationRules.NzbnLength} digits, or leave it empty.");
        RuleFor(r => r.GstNumber).Must(v => Length(v) <= OrganisationRules.GstNumberMaxLength && OrganisationRules.IsLine(v))
            .WithMessage($"A GST number has at most {OrganisationRules.GstNumberMaxLength} characters.");
        RuleFor(r => r.JurisdictionCode).Must(j => j is not null && Domain.Vehicles.Jurisdictions.All.Contains(j))
            .WithMessage($"Use one of: {string.Join(", ", Domain.Vehicles.Jurisdictions.All)}.");
        RuleFor(r => r.TimeZone).Must(z => z is not null && OrganisationRules.TimeZones.Contains(z))
            .WithMessage($"Use one of: {string.Join(", ", OrganisationRules.TimeZones)}.");
        RuleFor(r => r.Currency).Must(c => c is not null && OrganisationRules.Currencies.Contains(c))
            .WithMessage($"Use one of: {string.Join(", ", OrganisationRules.Currencies)}.");
        RuleFor(r => r.InternalNotes).Must(v => Length(v) <= OrganisationRules.InternalNotesMaxLength && OrganisationRules.IsNotes(v))
            .WithMessage($"Notes have at most {OrganisationRules.InternalNotesMaxLength} characters.");

        RuleFor(r => r.PrimaryContact).NotNull();
        RuleFor(r => r.PrimaryContact!.Name)
            .Must(v => Length(v) is >= 1 and <= OrganisationRules.ContactNameMaxLength && OrganisationRules.IsLine(v))
            .When(r => r.PrimaryContact is not null)
            .WithMessage($"A name has 1 to {OrganisationRules.ContactNameMaxLength} characters.");
        RuleFor(r => r.PrimaryContact!.Email).Must(OrganisationRules.IsEmail)
            .When(r => r.PrimaryContact is not null)
            .WithMessage("Enter a valid email of at most 254 characters.");
        RuleFor(r => r.PrimaryContact!.Phone)
            .Must(v => Length(v) <= OrganisationRules.PhoneMaxLength && OrganisationRules.IsLine(v))
            .When(r => r.PrimaryContact is not null)
            .WithMessage($"A phone number has at most {OrganisationRules.PhoneMaxLength} characters.");
        RuleFor(r => r.BillingEmail).Must(OrganisationRules.IsEmail).WithMessage("Enter a valid email of at most 254 characters.");

        RuleFor(r => r.PhysicalAddress).NotNull().SetValidator(new AddressRequestValidator()!);
        RuleFor(r => r.PhysicalAddress!.Country)
            .Must((r, country) => country == OrganisationRules.CountryOf(r.JurisdictionCode!))
            .When(r => r.PhysicalAddress?.Country is { } c && OrganisationRules.Countries.Contains(c)
                && r.JurisdictionCode is { } j && Domain.Vehicles.Jurisdictions.All.Contains(j))
            .WithMessage(r => $"The physical address must be in {OrganisationRules.CountryOf(r.JurisdictionCode!)}, the organisation's jurisdiction.");
        RuleFor(r => r.PostalAddress).SetValidator(new AddressRequestValidator()!).When(r => r.PostalAddress is not null);
    }

    private static int Length(string? value) => OrganisationRules.Clean(value)?.Length ?? 0;
}

public sealed class CreateOrganisationRequestValidator : AbstractValidator<CreateOrganisationRequest>
{
    public CreateOrganisationRequestValidator()
    {
        Include(new OrganisationFieldsValidator());
        RuleFor(r => r.FirstAdmin).NotNull();
        RuleFor(r => r.FirstAdmin!.Email).Must(OrganisationRules.IsEmail)
            .When(r => r.FirstAdmin is not null)
            .WithMessage("Enter a valid email of at most 254 characters.");
        RuleFor(r => r.FirstAdmin!.DisplayName)
            .Must(v => OrganisationRules.Clean(v) is { Length: <= UserFields.DisplayNameMaxLength } name && UserFields.IsPlainText(name))
            .When(r => r.FirstAdmin is not null)
            .WithMessage($"A name has 1 to {UserFields.DisplayNameMaxLength} characters.");
    }
}

public sealed class UpdateOrganisationRequestValidator : AbstractValidator<UpdateOrganisationRequest>
{
    public UpdateOrganisationRequestValidator()
    {
        Include(new OrganisationFieldsValidator());

        RuleFor(r => r.MaxFileSizeMb).Must(m => m is null or (>= 1 and <= Tenant.MaxFileSizeMbLimit))
            .WithMessage($"A whole number from 1 to {Tenant.MaxFileSizeMbLimit}.");

        // A missing version is refused, not taken as 0.
        RuleFor(r => r.RowVersion).NotNull();
    }
}

public sealed class ChangeOrganisationStatusRequestValidator : AbstractValidator<ChangeOrganisationStatusRequest>
{
    public ChangeOrganisationStatusRequestValidator()
    {
        RuleFor(r => r.Status).Must(s => ApiCodes.Parse<TenantStatus>(s) is not null)
            .WithMessage($"Use one of: {string.Join(", ", ApiCodes.All<TenantStatus>())}.");
        RuleFor(r => r.Reason).Must(v => (OrganisationRules.Clean(v)?.Length ?? 0) <= OrganisationRules.ReasonMaxLength && OrganisationRules.IsNotes(v))
            .WithMessage($"A reason has at most {OrganisationRules.ReasonMaxLength} characters.");
        RuleFor(r => r.RowVersion).NotNull();
    }
}

public sealed class ListOrganisationsRequestValidator : AbstractValidator<ListOrganisationsRequest>
{
    public ListOrganisationsRequestValidator()
    {
        RuleFor(r => r.Page).GreaterThanOrEqualTo(1);
        RuleFor(r => r.PageSize).InclusiveBetween(1, ListOrganisationsRequest.MaxPageSize);

        // The rows to skip, (Page - 1) * PageSize, must fit in an int (as ListUsersRequestValidator).
        RuleFor(r => r.Page)
            .Must((r, page) => ((long)page - 1) * r.PageSize <= int.MaxValue)
            .When(r => r.Page >= 1 && r.PageSize is >= 1 and <= ListOrganisationsRequest.MaxPageSize)
            .WithMessage("The page is too far into the list.");
        RuleFor(r => r.Search).MaximumLength(ListOrganisationsRequest.SearchMaxLength);
        RuleFor(r => r.Status)
            .Must(v => ApiCodes.Parse<TenantStatus>(v) is not null)
            .When(r => r.Status is not null)
            .WithMessage($"Use one of: {string.Join(", ", ApiCodes.All<TenantStatus>())}.");
        RuleFor(r => r.Sort)
            .Must(s => s is not null && ListOrganisationsRequest.SortFields.Contains(s.StartsWith('-') ? s[1..] : s)) // Null for an empty ?sort=.
            .WithMessage($"Sort by one of: {string.Join(", ", ListOrganisationsRequest.SortFields)}, with - for descending.");
    }
}
