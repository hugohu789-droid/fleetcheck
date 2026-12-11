namespace FleetCheck.Application.Common;

/// <summary>
/// "Today" as a calendar date (CLAUDE.md, Dates): the only source of the current date. Implemented in Infrastructure.
/// </summary>
public interface IBusinessDate
{
    /// <summary>Today's date for the current organisation, read at each call.</summary>
    DateOnly Today { get; }
}
