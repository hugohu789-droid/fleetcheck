namespace FleetCheck.Domain.Drivers;

/// <summary>Where a driver's licence stands today, from its expiry date alone.</summary>
public enum LicenceStatus
{
    /// <summary>No date was given, so FleetCheck says nothing about it.</summary>
    None,
    Ok,

    /// <summary>It can be renewed now with no time lost.</summary>
    Renewable,
    DueSoon,

    /// <summary>The day after the date, and later: the day itself is still valid.</summary>
    Overdue,
}

/// <summary>
/// The status of a driver's licence (specs/vehicles.md, "Driver licences and their reminder"; FR-V4). Pure: the
/// organisation's date comes in.
/// </summary>
/// <remarks>
/// That an expired licence stops new assignments is this product's choice, made so that nobody is given a vehicle they may
/// not drive: the Land Transport Act 1998 (New Zealand), s 5(1)(a), requires a driver to hold a current licence, and the
/// Road Transport Act 2013 (New South Wales), s 53(1), forbids driving unlicensed and employing or permitting it.
/// The two limits are settings of the product, not legal rules. From 6 months before, a New Zealand or New South Wales
/// licence can be renewed without losing time; 60 days leaves room for the weeks a new card takes.
/// </remarks>
public static class DriverLicence
{
    public const int RenewableMonths = 6;

    public const int DueSoonDays = 60;

    public static LicenceStatus StatusOf(DateOnly? expiresOn, DateOnly today) => expiresOn switch
    {
        null => LicenceStatus.None,
        { } date when date < today => LicenceStatus.Overdue,
        { } date when date <= DueSoonUntil(today) => LicenceStatus.DueSoon,
        { } date when date <= RenewableUntil(today) => LicenceStatus.Renewable,
        _ => LicenceStatus.Ok,
    };

    /// <summary>The last expiry date that is due soon today. The status as a limit, so the database can filter on it.</summary>
    public static DateOnly DueSoonUntil(DateOnly today) => today.AddDays(DueSoonDays);

    /// <summary>
    /// The last expiry date that can be renewed today: 6 months from today. On the last day of a month, also the days the
    /// later month has more of: a licence that expires on 31 August can be renewed from 28 February.
    /// </summary>
    public static DateOnly RenewableUntil(DateOnly today)
    {
        var sameDay = today.AddMonths(RenewableMonths);
        var endOfMonth = today.AddDays(1).AddMonths(RenewableMonths).AddDays(-1);
        return endOfMonth > sameDay ? endOfMonth : sameDay;
    }
}
