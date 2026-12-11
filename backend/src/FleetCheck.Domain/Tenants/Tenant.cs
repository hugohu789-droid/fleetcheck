using FleetCheck.Domain.Common;

namespace FleetCheck.Domain.Tenants;

/// <summary>An organisation using FleetCheck (SPEC 4.2). Every tenant-owned record belongs to one.</summary>
/// <remarks>
/// The name and time zone for now; the other organisation fields (FR-T1) come with the organisation screens after
/// Demo v1.
/// </remarks>
public sealed class Tenant : Entity
{
    // Columns are text; lengths are checked here, not by the database (docs/database.md).
    public const int NameMaxLength = 200;

    /// <summary>The time zone of both shared test organisations, and the default (specs/compliance-engine.md, Demo v1).</summary>
    public const string DefaultTimeZone = "Pacific/Auckland";

    /// <param name="timeZone">An IANA time zone name; the organisation's "today" is the date there.</param>
    /// <exception cref="ArgumentException">The name is empty or the time zone is not known.</exception>
    public Tenant(string name, string timeZone = DefaultTimeZone)
    {
        Name = ValidName(name);
        TimeZone = ValidTimeZone(timeZone);
    }

    public string Name { get; private set; }

    /// <summary>IANA name, e.g. <c>Pacific/Auckland</c>: "today" for the organisation's due items is the date there.</summary>
    public string TimeZone { get; private set; } = DefaultTimeZone;

    private static string ValidTimeZone(string timeZone)
    {
        // Converting between IANA and Windows names would accept "New Zealand Standard Time"; only IANA names are kept.
        if (string.IsNullOrWhiteSpace(timeZone)
            || !TimeZoneInfo.TryFindSystemTimeZoneById(timeZone, out var zone)
            || !zone.HasIanaId)
        {
            throw new ArgumentException($"Unknown time zone {timeZone}.", nameof(timeZone));
        }

        return timeZone;
    }

    private static string ValidName(string name)
    {
        var trimmed = name?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            throw new ArgumentException("An organisation needs a name.", nameof(name));
        }

        if (trimmed.Length > NameMaxLength)
        {
            throw new ArgumentException($"An organisation name can have at most {NameMaxLength} characters.", nameof(name));
        }

        return trimmed;
    }
}
