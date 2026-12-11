namespace FleetCheck.Application.Common;

/// <summary>
/// "Today" as a calendar date (CLAUDE.md, Dates): the only source of the current date. Implemented in Infrastructure.
/// </summary>
public interface IBusinessDate
{
    /// <summary>
    /// Today in the default time zone (<c>Pacific/Auckland</c>), read at each call. Only for checks where a day either
    /// way does not matter, such as a vehicle's latest model year; due items use <see cref="TodayIn"/>.
    /// </summary>
    DateOnly Today { get; }

    /// <summary>Today's date in an organisation's time zone (an IANA name), read at each call.</summary>
    DateOnly TodayIn(string timeZone);
}
