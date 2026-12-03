using FleetCheck.Domain.Common;

namespace FleetCheck.Domain.Tenants;

/// <summary>An organisation using FleetCheck (SPEC 4.2). Every tenant-owned record belongs to one.</summary>
/// <remarks>Only the name for now; the other organisation fields (FR-T1) come with the organisation screens in I2.</remarks>
public sealed class Tenant : Entity
{
    // Columns are text; lengths are checked here, not by the database (docs/database.md).
    public const int NameMaxLength = 200;

    public Tenant(string name)
    {
        Name = ValidName(name);
    }

    public string Name { get; private set; }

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
