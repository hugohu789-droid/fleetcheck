using FleetCheck.Application.Common;

namespace FleetCheck.Infrastructure.Time;

/// <summary>
/// Today's date in New Zealand (CLAUDE.md, Dates). Both shared test organisations are in Auckland; task 3 of Demo v1
/// adds each organisation's time zone (specs/compliance-engine.md, Status) and reads it from there.
/// </summary>
internal sealed class BusinessDate(TimeProvider time) : IBusinessDate
{
    private static readonly TimeZoneInfo _auckland = TimeZoneInfo.FindSystemTimeZoneById("Pacific/Auckland");

    public DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(time.GetUtcNow(), _auckland).DateTime);
}
