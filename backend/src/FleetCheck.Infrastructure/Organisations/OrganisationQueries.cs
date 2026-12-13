using FleetCheck.Application.Organisations;
using FleetCheck.Application.Vehicles;
using FleetCheck.Domain.Common;
using FleetCheck.Domain.Tenants;
using FleetCheck.Domain.Users;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FleetCheck.Infrastructure.Organisations;

/// <summary>
/// The Super Admin's reads of organisations (specs/organisations-and-subscriptions.md, Organisations). The tenant
/// table has no tenant filter: it is the list of organisations itself.
/// </summary>
internal sealed class OrganisationQueries(FleetCheckDbContext db) : IOrganisations
{
    public async Task<(IReadOnlyList<OrganisationSummaryResponse> Items, int Total)> ListAsync(
        ListOrganisationsRequest request, IQueryable<AppUser> allUsers, CancellationToken cancellationToken)
    {
        var tenants = db.Tenants.AsNoTracking();
        if (ApiCodes.Parse<TenantStatus>(request.Status) is { } status)
        {
            tenants = tenants.Where(t => t.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var pattern = $"%{EscapeLike(request.Search.Trim())}%";
            tenants = tenants.Where(t => EF.Functions.ILike(t.Code, pattern, "\\") || EF.Functions.ILike(t.Name, pattern, "\\"));
        }

        var total = await tenants.CountAsync(cancellationToken);

        // Each sort ends with the code, which is unique, so the order is total and pages neither overlap nor skip.
        // No organisation has a subscription yet, so the end date sorts like the code.
        var descending = request.Sort.StartsWith('-');
        tenants = request.Sort.TrimStart('-') switch
        {
            "tradingName" => descending ? tenants.OrderByDescending(t => t.Name).ThenBy(t => t.Code) : tenants.OrderBy(t => t.Name).ThenBy(t => t.Code),
            "status" => descending ? tenants.OrderByDescending(t => t.Status).ThenBy(t => t.Code) : tenants.OrderBy(t => t.Status).ThenBy(t => t.Code),
            _ => descending ? tenants.OrderByDescending(t => t.Code) : tenants.OrderBy(t => t.Code),
        };

        var rows = await tenants
            .Skip((request.Page - 1) * request.PageSize) // The validator keeps this within an int.
            .Take(request.PageSize)
            .Select(t => new
            {
                t.Id,
                t.Code,
                t.Name,
                t.Status,
                t.JurisdictionCode,
                ActiveUsers = allUsers.Count(u => u.TenantId == t.Id && u.Status == UserStatus.Active),
            })
            .ToListAsync(cancellationToken);

        return (rows.Select(r => new OrganisationSummaryResponse(
            r.Id, r.Code, r.Name, ApiCodes.Of(r.Status), r.JurisdictionCode, r.ActiveUsers, UserLimit: null, SubscriptionEndDate: null)).ToList(), total);
    }

    public async Task<OrganisationResponse?> FindAsync(Guid id, CancellationToken cancellationToken)
    {
        var row = await db.Tenants.AsNoTracking()
            .Where(t => t.Id == id)
            .Select(t => new { Tenant = t, RowVersion = EF.Property<uint>(t, AuditColumns.RowVersion) })
            .SingleOrDefaultAsync(cancellationToken);
        return row is null ? null : ToResponse(row.Tenant, row.RowVersion);
    }

    internal static OrganisationResponse ToResponse(Tenant t, uint rowVersion) => new(
        t.Id,
        t.Code,
        t.Name,
        t.LegalName,
        t.Nzbn,
        t.GstNumber,
        t.JurisdictionCode,
        t.TimeZone,
        t.Currency,
        ApiCodes.Of(t.Status),
        t.InternalNotes,
        t.PrimaryContact is { } c ? new ContactResponse(c.Name, c.Email, c.Phone) : null,
        t.BillingEmail,
        ToResponse(t.PhysicalAddress),
        ToResponse(t.PostalAddress),
        t.MaxFileSizeMb,
        rowVersion);

    private static AddressResponse? ToResponse(OrganisationAddress? a) =>
        a is null ? null : new AddressResponse(a.Line1, a.Line2, a.City, a.Region, a.Postcode, a.Country);

    private static string EscapeLike(string text) =>
        text.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);
}
