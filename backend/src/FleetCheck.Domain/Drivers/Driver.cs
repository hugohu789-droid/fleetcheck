using FleetCheck.Domain.Common;
using FleetCheck.Domain.Users;

namespace FleetCheck.Domain.Drivers;

public enum DriverStatus
{
    Active,

    /// <summary>Drives nothing and cannot be assigned; kept for the history.</summary>
    Archived,
}

/// <summary>
/// A person who drives the organisation's vehicles (specs/vehicles.md, FR-V4). Not a login: many drivers never sign in.
/// One who does is linked to their user, who then works with the vehicles assigned to the driver.
/// </summary>
public sealed class Driver : Entity, ITenantOwned
{
    public const int NameMaxLength = 100;

    /// <exception cref="ArgumentException">The name is empty, too long or not plain text.</exception>
    public Driver(string name)
    {
        Name = ValidName(name);
        Status = DriverStatus.Active;
    }

    public Guid TenantId { get; private set; }

    /// <summary>Not unique: two people can share a name.</summary>
    public string Name { get; private set; }

    /// <summary>The linked user; null for a driver who does not sign in. A user is linked to at most one driver.</summary>
    public Guid? UserId { get; private set; }

    public DriverStatus Status { get; private set; }

    /// <summary>
    /// The day the driver's licence expires, as they or whoever manages drivers entered it; null when not given. Nothing
    /// else of the licence is stored (specs/vehicles.md, "Driver licences and their reminder").
    /// </summary>
    public DateOnly? LicenceExpiresOn { get; private set; }

    /// <exception cref="ArgumentException">The name is empty, too long or not plain text.</exception>
    public void Rename(string name) => Name = ValidName(name);

    /// <summary>Links the driver to a user, or with null unlinks them. Whether the user is free is the caller's check.</summary>
    public void LinkTo(Guid? userId) => UserId = userId;

    /// <summary>Any date, also a past one, since it is what the card says; null clears it.</summary>
    public void SetLicence(DateOnly? expiresOn) => LicenceExpiresOn = expiresOn;

    /// <summary>The caller ends the driver's open assignments in the same transaction.</summary>
    public void Archive() => Status = DriverStatus.Archived;

    /// <summary>Old assignments stay ended (FR-V4).</summary>
    public void Restore() => Status = DriverStatus.Active;

    private static string ValidName(string name)
    {
        var value = name?.Trim() ?? string.Empty;
        if (value.Length is 0 or > NameMaxLength)
        {
            throw new ArgumentException($"A driver's name has 1 to {NameMaxLength} characters.", nameof(name));
        }

        return UserFields.IsPlainText(value) ? value : throw new ArgumentException(UserFields.PlainTextMessage, nameof(name));
    }
}
