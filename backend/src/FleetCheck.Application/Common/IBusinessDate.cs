namespace FleetCheck.Application.Common;

/// <summary>
/// "Today" as a calendar date (CLAUDE.md, Dates): the only source of the current date. Implemented in Infrastructure.
/// </summary>
public interface IBusinessDate
{
    /// <summary>
    /// Today's date, read at each call: New Zealand's (Pacific/Auckland) until task 3 of Demo v1 adds each organisation's
    /// time zone (specs/compliance-engine.md, Status).
    /// </summary>
    DateOnly Today { get; }
}
