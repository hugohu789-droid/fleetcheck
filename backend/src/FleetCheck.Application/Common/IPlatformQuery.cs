using FleetCheck.Domain.Common;

namespace FleetCheck.Application.Common;

/// <summary>
/// Reads tenant-owned data across every organisation, for Super Admin platform features only (SPEC 7.1
/// rule 2). Each call is logged with the user and the reason. The endpoint that uses it must be limited
/// to the Super Admin by its permission policy.
/// </summary>
/// <remarks>
/// One of two places allowed to switch off the tenant filter. The other is Infrastructure's
/// SignInLookup, which only finds accounts by email for sign-in (FR-A1). Architecture.Tests/QueryFilterTests
/// fails any other use.
/// </remarks>
public interface IPlatformQuery
{
    /// <summary>Every organisation's rows of <typeparamref name="T"/>, without the tenant filter.</summary>
    /// <param name="reason">Why the filter is switched off, e.g. "Platform dashboard: vehicles per organisation". A fixed text, never user input or personal data: it is logged.</param>
    IQueryable<T> AllTenants<T>(string reason) where T : class, ITenantOwned;
}
