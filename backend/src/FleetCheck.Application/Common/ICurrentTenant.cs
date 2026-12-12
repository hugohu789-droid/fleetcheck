namespace FleetCheck.Application.Common;

/// <summary>
/// The organisation whose data the current code may read and write (SPEC 7.1 rule 1). It comes from
/// the signed-in user's token or, outside a web request (jobs, imports), from <see cref="TenantScope"/>;
/// never from a request body, query string or route. The one exception is the Super Admin's platform endpoints,
/// which open a <see cref="TenantScope"/> for the organisation in their route.
/// </summary>
public interface ICurrentTenant
{
    /// <summary>
    /// The organisation's ID, or null when there is none: nobody signed in, the Super Admin (who
    /// belongs to no organisation), or code outside a request that has not opened a tenant scope.
    /// Reading or writing tenant data with no tenant throws <see cref="TenantContextMissingException"/>.
    /// </summary>
    Guid? TenantId { get; }
}
