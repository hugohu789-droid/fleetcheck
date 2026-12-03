namespace FleetCheck.Application.Common;

/// <summary>Names of the FleetCheck claims in an access token, shared by the code that issues and reads it.</summary>
public static class ClaimNames
{
    /// <summary>The user's ID (JWT <c>sub</c>): an <c>app_user</c> ID, or a <c>platform_user</c> ID when there is no <see cref="TenantId"/>.</summary>
    public const string Subject = "sub";

    /// <summary>The user's organisation. Absent for the Super Admin, who belongs to none.</summary>
    public const string TenantId = "tenant_id";

    /// <summary>One claim per permission code the user's roles grant (SPEC 3.2); checked by the policy of the same name.</summary>
    public const string Permission = "permission";
}
