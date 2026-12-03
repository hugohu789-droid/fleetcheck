namespace FleetCheck.Application.Common;

/// <summary>
/// Tenant data was read or written with no current tenant (SPEC 7.1 rule 4: fail instead of reading
/// everything). A programming error, so it is not mapped to a client status: the request fails with 500
/// and the error is logged.
/// </summary>
public sealed class TenantContextMissingException()
    : InvalidOperationException(
        "Tenant data was accessed with no current tenant. Sign in as an organisation user, or run the code "
        + "inside TenantScope.For(tenantId); Super Admin features use IPlatformQuery.");
