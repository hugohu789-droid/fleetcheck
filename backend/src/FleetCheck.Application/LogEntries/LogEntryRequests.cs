using FleetCheck.Application.Vehicles;
using FleetCheck.Domain.LogEntries;

namespace FleetCheck.Application.LogEntries;

/// <summary>
/// The fields <c>POST</c> and <c>PUT /api/log-entries</c> both take (specs/maintenance-and-usage.md, "Vehicle log",
/// task 2). Which ones an entry may have depends on its type (<see cref="LogEntryDetails.Check"/>); a field of another
/// type is refused, not ignored.
/// </summary>
public interface ILogEntryFields
{
    /// <summary>Today or earlier.</summary>
#pragma warning disable CA1716 // "Date" is a keyword in Visual Basic only, and the name the API gives the field.
    DateOnly? Date { get; }
#pragma warning restore CA1716

    /// <summary>What was paid, GST included, in the organisation's currency.</summary>
    decimal? Amount { get; }

    /// <summary>As printed on the receipt, at most the amount; never calculated.</summary>
    decimal? GstAmount { get; }

    /// <summary>At most 100 characters.</summary>
    string? Supplier { get; }

    /// <summary>0 to 2,000,000.</summary>
    int? OdometerKm { get; }

    /// <summary><c>company</c> (when left out) or <c>personal</c>.</summary>
    string? PaymentMethod { get; }

    /// <summary>At most 1000 characters.</summary>
    string? Notes { get; }

    /// <summary>Required for <c>fuel</c>.</summary>
    decimal? Litres { get; }

    /// <summary>For <c>fuel</c>.</summary>
    bool? IsFullTank { get; }

    /// <summary>Required for <c>charging</c>.</summary>
    decimal? Kwh { get; }

    /// <summary>For <c>charging</c>: <c>home</c>, <c>work</c> or <c>public</c>.</summary>
    string? ChargingPlace { get; }

    /// <summary>Required for <c>service</c>, <c>repair</c> and <c>tyres</c>, at most 1000 characters.</summary>
    string? Description { get; }

    /// <summary>For <c>service</c>, after its date.</summary>
    DateOnly? NextServiceDate { get; }

    /// <summary>For <c>service</c>, above its reading.</summary>
    int? NextServiceKm { get; }

    /// <summary>Required for <c>other</c>, at most 100 characters: what it was.</summary>
    string? Title { get; }
}

/// <summary>The body of <c>POST /api/log-entries</c>.</summary>
/// <param name="Type">
/// <c>fuel</c>, <c>charging</c>, <c>service</c>, <c>repair</c>, <c>tyres</c>, <c>tolls</c>, <c>parking</c>,
/// <c>insurance</c>, <c>cleaning</c> or <c>other</c>. A <c>compliance</c> entry is made with its record.
/// </param>
/// <param name="OdometerKm">On an entry of today it is also added as a reading, so not lower than the latest (FR-V3a).</param>
public sealed record CreateLogEntryRequest(
    Guid? VehicleId,
    string? Type,
    DateOnly? Date,
    decimal? Amount = null,
    decimal? GstAmount = null,
    string? Supplier = null,
    int? OdometerKm = null,
    string? PaymentMethod = null,
    string? Notes = null,
    decimal? Litres = null,
    bool? IsFullTank = null,
    decimal? Kwh = null,
    string? ChargingPlace = null,
    string? Description = null,
    DateOnly? NextServiceDate = null,
    int? NextServiceKm = null,
    string? Title = null) : ILogEntryFields;

/// <summary>The body of <c>PUT /api/log-entries/{id}</c>: every field as it is to be. It changes no odometer reading.</summary>
/// <param name="RowVersion">From <see cref="LogEntryResponse.RowVersion"/>; required.</param>
public sealed record UpdateLogEntryRequest(
    DateOnly? Date,
    decimal? Amount = null,
    decimal? GstAmount = null,
    string? Supplier = null,
    int? OdometerKm = null,
    string? PaymentMethod = null,
    string? Notes = null,
    decimal? Litres = null,
    bool? IsFullTank = null,
    decimal? Kwh = null,
    string? ChargingPlace = null,
    string? Description = null,
    DateOnly? NextServiceDate = null,
    int? NextServiceKm = null,
    string? Title = null,
    uint? RowVersion = null) : ILogEntryFields;

/// <summary>The body of <c>POST /api/log-entries/{id}/remove</c>.</summary>
public sealed record RemoveLogEntryRequest(uint? RowVersion);

/// <summary>The query of <c>GET /api/log-entries</c>.</summary>
public sealed record ListLogEntriesRequest
{
    public const int DefaultPageSize = 20;

    public const int MaxPageSize = 100;

    /// <summary>The sort fields; <c>-field</c> sorts descending.</summary>
    public static IReadOnlyList<string> SortFields { get; } = ["date", "amount"];

    /// <summary>The page number, from 1.</summary>
    public int Page { get; init; } = 1;

    /// <summary>Entries per page, 1 to 100.</summary>
    public int PageSize { get; init; } = DefaultPageSize;

    public Guid? VehicleId { get; init; }

    /// <summary>One type, as <see cref="CreateLogEntryRequest.Type"/>, or <c>compliance</c>.</summary>
    public string? Type { get; init; }

    /// <summary>
    /// <c>costs</c> (also the maintenance entries that have an amount, for who may read both) or <c>maintenance</c>.
    /// Everything the caller may read when left out.
    /// </summary>
    public string? Menu { get; init; }

    /// <summary>The first date, included.</summary>
    public DateOnly? From { get; init; }

    /// <summary>The last date, included.</summary>
    public DateOnly? To { get; init; }

    /// <summary><c>company</c> or <c>personal</c>.</summary>
    public string? PaymentMethod { get; init; }

    /// <summary><c>date</c> or <c>amount</c>, each with a leading <c>-</c> for descending.</summary>
    public string Sort { get; init; } = "-date";
}

public static class LogEntryFields
{
    /// <summary>The Domain's fields of a request whose codes and date its validator has checked.</summary>
    public static LogEntryDetails ToDetails(this ILogEntryFields r) => new(
        r.Date!.Value, // Required by the validator.
        r.Amount,
        r.GstAmount,
        r.Supplier,
        r.OdometerKm,
        ApiCodes.Parse<PaymentMethod>(r.PaymentMethod) ?? Domain.LogEntries.PaymentMethod.Company,
        r.Notes,
        r.Litres,
        r.IsFullTank,
        r.Kwh,
        ApiCodes.Parse<ChargingPlace>(r.ChargingPlace),
        r.Description,
        r.NextServiceDate,
        r.NextServiceKm,
        r.Title);
}
