namespace FleetCheck.Application.Common;

/// <summary>Names of the FleetCheck claims in an access token, shared by the code that issues and reads it.</summary>
public static class ClaimNames
{
    /// <summary>The user's organisation. Absent for the Super Admin, who belongs to none.</summary>
    public const string TenantId = "tenant_id";
}
