using FleetCheck.Domain.Common;

namespace FleetCheck.Domain.LogEntries;

/// <summary>
/// Something done to or spent on a vehicle (specs/maintenance-and-usage.md, "Vehicle log", task 2). Its vehicle and type
/// never change; removing it keeps the row.
/// </summary>
public sealed class LogEntry : Entity, ITenantOwned
{
    /// <param name="currency">The organisation's currency now; the entry keeps it.</param>
    /// <param name="complianceRecordId">The record it is the cost of: for <see cref="LogEntryType.Compliance"/>, and only for it.</param>
    /// <exception cref="ArgumentException">The fields break a rule of <see cref="LogEntryDetails.Check"/>.</exception>
    public LogEntry(Guid vehicleId, LogEntryType type, LogEntryDetails details, string currency, Guid? complianceRecordId = null)
    {
        if (type == LogEntryType.Compliance != complianceRecordId is not null)
        {
            throw new ArgumentException("A compliance entry belongs to a compliance record, and no other entry does.", nameof(complianceRecordId));
        }

        VehicleId = vehicleId;
        Type = type;
        Currency = currency.Length == 3 ? currency : throw new ArgumentException("A currency has 3 letters.", nameof(currency));
        ComplianceRecordId = complianceRecordId;
        Set(details);
    }

    // For EF Core, which sets the stored values.
    private LogEntry()
    {
        Currency = string.Empty;
    }

    public Guid TenantId { get; private set; }

    public Guid VehicleId { get; private set; }

    public LogEntryType Type { get; private set; }

    public LogEntryStatus Status { get; private set; }

    public Guid? ComplianceRecordId { get; private set; }

    public DateOnly Date { get; private set; }

    public decimal? Amount { get; private set; }

    public decimal? GstAmount { get; private set; }

    public string Currency { get; private set; }

    public PaymentMethod PaymentMethod { get; private set; }

    public string? Supplier { get; private set; }

    public int? OdometerKm { get; private set; }

    public string? Notes { get; private set; }

    public decimal? Litres { get; private set; }

    public bool? IsFullTank { get; private set; }

    public decimal? Kwh { get; private set; }

    public ChargingPlace? ChargingPlace { get; private set; }

    public string? Description { get; private set; }

    public DateOnly? NextServiceDate { get; private set; }

    public int? NextServiceKm { get; private set; }

    public string? Title { get; private set; }

    /// <exception cref="ArgumentException">The fields break a rule, or the date of a compliance entry, which is its record's, changes.</exception>
    /// <exception cref="InvalidOperationException">The entry was removed.</exception>
    public void Change(LogEntryDetails details)
    {
        EnsureActive();
        if (Type == LogEntryType.Compliance && details.Date != Date)
        {
            throw new ArgumentException("The date is the compliance record's.", nameof(details));
        }

        Set(details);
    }

    /// <exception cref="InvalidOperationException">The entry was removed already.</exception>
    public void Remove()
    {
        EnsureActive();
        Status = LogEntryStatus.Removed;
    }

    private void EnsureActive()
    {
        if (Status != LogEntryStatus.Active)
        {
            throw new InvalidOperationException("A removed entry is not changed.");
        }
    }

    private void Set(LogEntryDetails details)
    {
        if (details.Check(Type) is [var (field, message), ..])
        {
            throw new ArgumentException($"{field}: {message}", nameof(details));
        }

        Date = details.Date;
        Amount = details.Amount;
        GstAmount = details.GstAmount;
        PaymentMethod = details.PaymentMethod;
        Supplier = LogEntryDetails.Text(details.Supplier);
        OdometerKm = details.OdometerKm;
        Notes = LogEntryDetails.Text(details.Notes);
        Litres = details.Litres;
        IsFullTank = Type == LogEntryType.Fuel ? details.IsFullTank ?? false : null;
        Kwh = details.Kwh;
        ChargingPlace = details.ChargingPlace;
        Description = LogEntryDetails.Text(details.Description);
        NextServiceDate = details.NextServiceDate;
        NextServiceKm = details.NextServiceKm;
        Title = LogEntryDetails.Text(details.Title);
    }
}
