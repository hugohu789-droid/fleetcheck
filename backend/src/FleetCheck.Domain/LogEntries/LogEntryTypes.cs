namespace FleetCheck.Domain.LogEntries;

/// <summary>What was done to or spent on a vehicle (specs/maintenance-and-usage.md, "Vehicle log", task 2).</summary>
public enum LogEntryType
{
    Fuel,
    Charging,
    Service,
    Repair,
    Tyres,
    Tolls,
    Parking,
    Insurance,
    Cleaning,
    Other,

    /// <summary>What a compliance record cost. Made with the record, never by hand.</summary>
    Compliance,
}

/// <summary>The menu an entry's type belongs to, which decides the permissions it needs.</summary>
public enum LogEntryMenu
{
    Costs,
    Maintenance,
}

public enum LogEntryStatus
{
    Active,

    /// <summary>In no list or total; the row is kept (docs/database.md, no physical delete).</summary>
    Removed,
}

/// <summary>Who paid. <see cref="Personal"/> is only a mark: nothing follows a repayment.</summary>
public enum PaymentMethod
{
    Company,
    Personal,
}

public enum ChargingPlace
{
    Home,
    Work,
    Public,
}

public static class LogEntryTypes
{
    /// <summary>The types under Maintenance; every other one is under Costs.</summary>
    public static IReadOnlyList<LogEntryType> Maintenance { get; } = [LogEntryType.Service, LogEntryType.Repair, LogEntryType.Tyres];

    public static IReadOnlyList<LogEntryType> Costs { get; } = Enum.GetValues<LogEntryType>().Except(Maintenance).ToList();

    public static LogEntryMenu MenuOf(LogEntryType type) => Maintenance.Contains(type) ? LogEntryMenu.Maintenance : LogEntryMenu.Costs;

    public static IReadOnlyList<LogEntryType> Of(LogEntryMenu menu) => menu == LogEntryMenu.Maintenance ? Maintenance : Costs;
}
