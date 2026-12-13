namespace FleetCheck.Domain.Authorization;

/// <summary>Which of the organisation's vehicles a role reaches (specs/roles-and-permissions.md, 3.4).</summary>
public enum VehicleScope
{
    /// <summary>Every vehicle. One such role is enough for a user to see them all.</summary>
    All,

    /// <summary>Only the vehicles now assigned to the driver linked to the user.</summary>
    Assigned,
}
