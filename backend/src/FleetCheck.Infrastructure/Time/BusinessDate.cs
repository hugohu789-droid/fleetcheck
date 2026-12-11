using FleetCheck.Application.Common;
using FleetCheck.Domain.Tenants;

namespace FleetCheck.Infrastructure.Time;

/// <summary>
/// The date in an organisation's time zone, from the injected clock (CLAUDE.md, Dates; specs/compliance-engine.md,
/// Demo v1, Status). Today in Auckland starts at 11:00 or 12:00 UTC the day before, depending on daylight saving.
/// </summary>
internal sealed class BusinessDate(TimeProvider time) : IBusinessDate
{
    public DateOnly Today => TodayIn(Tenant.DefaultTimeZone);

    public DateOnly TodayIn(string timeZone)
    {
        // The organisation's zone is checked when it is set (Tenant), so an unknown name here is a defect.
        var zone = TimeZoneInfo.FindSystemTimeZoneById(timeZone);
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(time.GetUtcNow(), zone).DateTime);
    }
}
