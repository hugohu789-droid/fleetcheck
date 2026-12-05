using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace FleetCheck.Api;

/// <summary>
/// Takes the client IP and scheme from X-Forwarded-For and X-Forwarded-Proto, only from our own proxy.
/// The login rate limit (SPEC FR-A1) and the security log (FR-L2) need the real client's address.
/// </summary>
/// <remarks>
/// <para>
/// In Azure the API has internal ingress only, so a request reaches it from Nginx, through the Container
/// Apps environment's private network; in Docker Compose the API's port is not published, so only Nginx
/// reaches it there too. Nginx is where the client is decided: it keeps only the address Azure's public
/// ingress appended, drops what the client sent, and passes one X-Forwarded-For value
/// (frontend/nginx/default.conf.template).
/// </para>
/// <para>
/// The API therefore trusts the headers only from a private address. Azure does not document the
/// addresses its ingress uses inside an environment, so every private range is listed, not one subnet.
/// The internal ingress may append Nginx's own address, so up to two entries are read from the right;
/// reading stops at the first address that is not private, so an address the client put in front of its
/// own is never taken. A request from any other address keeps its own IP and scheme.
/// </para>
/// <para>
/// Neither the client IP nor the scheme is yet checked through Azure's internal ingress between Nginx and
/// the API, whose handling of these headers is not documented: it may overwrite X-Forwarded-Proto with the
/// http of that hop, as the public ingress overwrites a client's, and if it replaced X-Forwarded-For or
/// added more than one private entry, every client would look like one IP. The login rate limit
/// (Auth/LoginRateLimit) reads the IP. By Hugo's decision (PR #50) it is deployed first and checked on the
/// live site straight after, as the README describes; if the check fails, it is reverted.
/// </para>
/// </remarks>
internal static class ForwardedHeadersSetup
{
    private static readonly string[] _privateNetworks =
    [
        "10.0.0.0/8",
        "172.16.0.0/12",
        "192.168.0.0/16",
        "100.64.0.0/10", // Shared address space, used inside cloud platforms.
        "127.0.0.0/8",
        "fc00::/7", // IPv6 unique local addresses.
        "::1/128",
    ];

    public static IServiceCollection AddForwardedHeadersFromOurProxy(this IServiceCollection services) =>
        services.Configure<ForwardedHeadersOptions>(options =>
        {
            // X-Forwarded-Host is not taken: the API does not build links from the host.
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.ForwardLimit = 2;
            options.KnownProxies.Clear();
            options.KnownIPNetworks.Clear();
            foreach (var network in _privateNetworks)
            {
                options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
            }
        });
}
