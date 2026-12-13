using FleetCheck.Domain.Vehicles;

namespace FleetCheck.Domain.LogEntries;

/// <summary>The fields of a log entry that can be changed. Which ones an entry may have depends on its type.</summary>
/// <param name="Amount">What was paid, GST included, in the entry's currency.</param>
/// <param name="GstAmount">As printed on the receipt; never calculated.</param>
/// <param name="OdometerKm">The reading at the time, which can be lower than the vehicle's latest.</param>
public sealed record LogEntryDetails(
    DateOnly Date,
    decimal? Amount = null,
    decimal? GstAmount = null,
    string? Supplier = null,
    int? OdometerKm = null,
    PaymentMethod PaymentMethod = PaymentMethod.Company,
    string? Notes = null,
    decimal? Litres = null,
    bool? IsFullTank = null,
    decimal? Kwh = null,
    ChargingPlace? ChargingPlace = null,
    string? Description = null,
    DateOnly? NextServiceDate = null,
    int? NextServiceKm = null,
    string? Title = null)
{
    public const int SupplierMaxLength = 100;
    public const int NotesMaxLength = 1000;
    public const int DescriptionMaxLength = 1000;
    public const int TitleMaxLength = 100;
    public const decimal MaxAmount = 9_999_999.99m;

    /// <summary>The most litres or kWh of one entry: well above the largest truck's tank.</summary>
    public const decimal MaxQuantity = 10_000m;

    // Optional for maintenance (warranty work has no price) and for "other", which can be a note with no cost.
    private static readonly LogEntryType[] _amountOptional = [.. LogEntryTypes.Maintenance, LogEntryType.Other];

    /// <summary>
    /// What is wrong with these fields for an entry of <paramref name="type"/>, each with the field it is about; empty
    /// when nothing is. The one place these rules are written: the API's validator, a change of an entry and the entity
    /// all ask here. That the date is not in the future is checked where today is known.
    /// </summary>
    public IReadOnlyList<(string Field, string Message)> Check(LogEntryType type)
    {
        var errors = new List<(string, string)>();
        void Refuse(bool when, string field, string message)
        {
            if (when && !errors.Exists(e => e.Item1 == field))
            {
                errors.Add((field, message));
            }
        }

        // Free charging is worth writing down; a toll or a tank of fuel with no price is a mistake.
        var zeroAllowed = type == LogEntryType.Charging || _amountOptional.Contains(type);
        Refuse(Amount is null && !_amountOptional.Contains(type), nameof(Amount), "Give what was paid.");
        Refuse(Amount < 0 || (Amount == 0 && !zeroAllowed), nameof(Amount), "The amount is more than 0.");
        Refuse(Amount > MaxAmount || !HasDecimals(Amount, 2), nameof(Amount), "The amount is at most 9,999,999.99, with cents.");
        Refuse(GstAmount is not null && Amount is null, nameof(GstAmount), "GST is part of an amount; give the amount too.");
        Refuse(GstAmount < 0 || GstAmount > Amount, nameof(GstAmount), "GST is between 0 and the amount.");
        Refuse(!HasDecimals(GstAmount, 2), nameof(GstAmount), "GST has at most 2 decimals.");

        var fuel = type == LogEntryType.Fuel;
        Refuse(fuel && !IsQuantity(Litres), nameof(Litres), "Give the litres: more than 0, at most 10,000, with up to 3 decimals.");
        Refuse(!fuel && Litres is not null, nameof(Litres), "Only a fuel entry has litres.");
        Refuse(!fuel && IsFullTank is not null, nameof(IsFullTank), "Only a fuel entry has a full tank.");

        var charging = type == LogEntryType.Charging;
        Refuse(charging && !IsQuantity(Kwh), nameof(Kwh), "Give the kWh: more than 0, at most 10,000, with up to 3 decimals.");
        Refuse(!charging && Kwh is not null, nameof(Kwh), "Only a charging entry has kWh.");
        Refuse(!charging && ChargingPlace is not null, nameof(ChargingPlace), "Only a charging entry has a charging place.");

        var maintenance = LogEntryTypes.MenuOf(type) == LogEntryMenu.Maintenance;
        Refuse(maintenance && string.IsNullOrWhiteSpace(Description), nameof(Description), "Say what was done.");
        Refuse(!maintenance && !string.IsNullOrWhiteSpace(Description), nameof(Description), "Only a maintenance entry has a description.");
        Refuse(TooLong(Description, DescriptionMaxLength), nameof(Description), $"A description has at most {DescriptionMaxLength} characters.");

        var service = type == LogEntryType.Service;
        Refuse(!service && NextServiceDate is not null, nameof(NextServiceDate), "Only a service has a next service.");
        Refuse(NextServiceDate <= Date, nameof(NextServiceDate), "The next service is after this one.");
        Refuse(!service && NextServiceKm is not null, nameof(NextServiceKm), "Only a service has a next service.");
        Refuse(NextServiceKm is < 0 or > OdometerReading.MaxReadingKm, nameof(NextServiceKm), "A reading is 0 to 2,000,000 km.");
        Refuse(NextServiceKm <= OdometerKm, nameof(NextServiceKm), "The next service is after this reading.");

        var other = type == LogEntryType.Other;
        Refuse(other && string.IsNullOrWhiteSpace(Title), nameof(Title), "Say what it was.");
        Refuse(!other && !string.IsNullOrWhiteSpace(Title), nameof(Title), "Only an entry of type other has a title.");
        Refuse(TooLong(Title, TitleMaxLength), nameof(Title), $"A title has at most {TitleMaxLength} characters.");

        Refuse(OdometerKm is < 0 or > OdometerReading.MaxReadingKm, nameof(OdometerKm), "A reading is 0 to 2,000,000 km.");
        Refuse(TooLong(Supplier, SupplierMaxLength), nameof(Supplier), $"A supplier has at most {SupplierMaxLength} characters.");
        Refuse(TooLong(Notes, NotesMaxLength), nameof(Notes), $"Notes have at most {NotesMaxLength} characters.");
        return errors;
    }

    /// <summary>Trimmed, a blank text as none, as the entry stores them.</summary>
    internal static string? Text(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static bool TooLong(string? value, int maxLength) => value?.Trim().Length > maxLength;

    private static bool IsQuantity(decimal? value) => value is > 0 and <= MaxQuantity && HasDecimals(value, 3);

    private static bool HasDecimals(decimal? value, int atMost) => value is null || decimal.Round(value.Value, atMost) == value;
}
