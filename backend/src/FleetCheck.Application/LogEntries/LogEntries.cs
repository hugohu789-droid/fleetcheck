using FleetCheck.Application.Authorization;
using FleetCheck.Application.Common;
using FleetCheck.Application.Drivers;
using FleetCheck.Application.Files;
using FleetCheck.Domain.LogEntries;

namespace FleetCheck.Application.LogEntries;

/// <summary>Something done to or spent on a vehicle (specs/maintenance-and-usage.md, "Vehicle log", task 2).</summary>
/// <param name="Type">As in <see cref="CreateLogEntryRequest.Type"/>, or <c>compliance</c>: what a compliance record cost.</param>
/// <param name="Currency">The organisation's when the entry was added.</param>
/// <param name="PaymentMethod"><c>company</c> or <c>personal</c>.</param>
/// <param name="ObligationCode">For <c>compliance</c>, its record's: <c>wof</c>, <c>cof</c>, <c>rego</c> or <c>ruc</c>.</param>
/// <param name="AddedBy">Null when the system added it.</param>
/// <param name="AddedAt">When it was entered, UTC; <paramref name="Date"/> is the day it happened.</param>
/// <param name="CanChange">The caller may change or remove it now.</param>
/// <param name="Files">Its receipts and photos, oldest first.</param>
/// <param name="RowVersion">A change sends back the one read, and a stale one gets 409.</param>
public sealed record LogEntryResponse(
    Guid Id,
    AssignedVehicleResponse Vehicle,
    string Type,
    DateOnly Date,
    decimal? Amount,
    decimal? GstAmount,
    string Currency,
    string PaymentMethod,
    string? Supplier,
    int? OdometerKm,
    string? Notes,
    decimal? Litres,
    bool? IsFullTank,
    decimal? Kwh,
    string? ChargingPlace,
    string? Description,
    DateOnly? NextServiceDate,
    int? NextServiceKm,
    string? Title,
    string? ObligationCode,
    PersonResponse? AddedBy,
    DateTimeOffset AddedAt,
    bool CanChange,
    IReadOnlyList<FileResponse> Files,
    uint RowVersion);

/// <summary>One page of entries, and what all the matching ones cost.</summary>
/// <param name="TotalAmount">
/// The amounts of every entry the filters match, not this page's. Only those in <paramref name="Currency"/>: two
/// currencies cannot be added up.
/// </param>
/// <param name="Currency">The organisation's currency now.</param>
public sealed record LogEntryListResponse(
    IReadOnlyList<LogEntryResponse> Items, int Total, int Page, int PageSize, decimal TotalAmount, string Currency);

/// <summary>Which permissions an entry needs: by the menu its type is under.</summary>
public static class LogEntryPermissions
{
    public static string Read(LogEntryType type) =>
        LogEntryTypes.MenuOf(type) == LogEntryMenu.Maintenance ? Permissions.MaintenanceRead : Permissions.CostRead;

    public static string Write(LogEntryType type) =>
        LogEntryTypes.MenuOf(type) == LogEntryMenu.Maintenance ? Permissions.MaintenanceWrite : Permissions.CostWrite;

    /// <summary>The types whose entries the user may read.</summary>
    public static IReadOnlyList<LogEntryType> Readable(ICurrentUser user) => Enum.GetValues<LogEntryType>().Where(t => user.Holds(Read(t))).ToList();

    /// <exception cref="ForbiddenException">The user may not write entries of the type.</exception>
    public static void EnsureMayWrite(this ICurrentUser user, LogEntryType type)
    {
        if (!user.Holds(Write(type)))
        {
            throw new ForbiddenException("Your roles do not allow entries of this type.");
        }
    }
}

/// <summary>
/// The log entries the caller may see, through the tenant filter: another organisation's entry gets the same 404 as a
/// made-up ID (SPEC 7.1 rule 7), and so does a colleague's for someone limited to assigned vehicles. Implemented in
/// Infrastructure. Each method takes a request its validator has passed.
/// </summary>
public interface ILogEntries
{
    /// <exception cref="ForbiddenException">The caller may read none of the types asked for.</exception>
    /// <exception cref="NotFoundException">No such vehicle the caller may see.</exception>
    Task<LogEntryListResponse> ListAsync(ListLogEntriesRequest request, CancellationToken cancellationToken);

    /// <exception cref="NotFoundException">No such entry the caller may see.</exception>
    Task<LogEntryResponse> GetAsync(Guid id, CancellationToken cancellationToken);
}

/// <summary>Changes to the log entries; see <see cref="ILogEntries"/> for which ones.</summary>
public interface ILogEntryUpdates
{
    /// <summary>Adds an entry, and its reading when it is of today; returns its ID.</summary>
    /// <exception cref="NotFoundException">No such vehicle the caller may see.</exception>
    /// <exception cref="ForbiddenException">
    /// The caller may not write the type, or does not edit vehicles and this one is not assigned to them.
    /// </exception>
    /// <exception cref="FieldInvalidException">The date is in the future, or the reading of today lower than the latest.</exception>
    Task<Guid> CreateAsync(CreateLogEntryRequest request, CancellationToken cancellationToken);

    /// <exception cref="NotFoundException">No such entry the caller may see.</exception>
    /// <exception cref="ForbiddenException">
    /// The caller may not write the type; or does not edit vehicles, and it is someone else's, older than 7 days, or of a
    /// vehicle no longer assigned to them.
    /// </exception>
    /// <exception cref="ConflictException">It changed since the version read.</exception>
    /// <exception cref="FieldInvalidException">A field is wrong for the entry's type.</exception>
    Task UpdateAsync(Guid id, UpdateLogEntryRequest request, CancellationToken cancellationToken);

    /// <summary>Takes the entry out of every list and total. The row stays, and so does a reading it added.</summary>
    /// <exception cref="NotFoundException">As for changing.</exception>
    /// <exception cref="ForbiddenException">As for changing.</exception>
    /// <exception cref="ConflictException">As for changing.</exception>
    Task RemoveAsync(Guid id, uint rowVersion, CancellationToken cancellationToken);
}

/// <summary>Use case for <c>GET /api/log-entries</c>.</summary>
public sealed class ListLogEntries(ILogEntries entries, ICurrentUser user)
{
    public Task<LogEntryListResponse> ExecuteAsync(ListLogEntriesRequest request, CancellationToken cancellationToken)
    {
        user.EnsureOrganisationUser();
        return entries.ListAsync(request, cancellationToken);
    }
}

/// <summary>Use case for <c>POST /api/log-entries</c>.</summary>
public sealed class CreateLogEntry(ILogEntryUpdates updates, ILogEntries entries, ICurrentUser user)
{
    public async Task<LogEntryResponse> ExecuteAsync(CreateLogEntryRequest request, CancellationToken cancellationToken)
    {
        user.EnsureOrganisationUser();
        return await entries.GetAsync(await updates.CreateAsync(request, cancellationToken), cancellationToken);
    }
}

/// <summary>Use case for <c>PUT /api/log-entries/{id}</c>.</summary>
public sealed class UpdateLogEntry(ILogEntryUpdates updates, ILogEntries entries, ICurrentUser user)
{
    public async Task<LogEntryResponse> ExecuteAsync(Guid id, UpdateLogEntryRequest request, CancellationToken cancellationToken)
    {
        user.EnsureOrganisationUser();
        await updates.UpdateAsync(id, request, cancellationToken);
        return await entries.GetAsync(id, cancellationToken);
    }
}

/// <summary>Use case for <c>POST /api/log-entries/{id}/remove</c>.</summary>
public sealed class RemoveLogEntry(ILogEntryUpdates updates, ICurrentUser user)
{
    public Task ExecuteAsync(Guid id, RemoveLogEntryRequest request, CancellationToken cancellationToken)
    {
        user.EnsureOrganisationUser();
        return updates.RemoveAsync(id, request.RowVersion!.Value, cancellationToken); // Required by the validator.
    }
}
