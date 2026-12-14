using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace FleetCheck.Api;

/// <summary>
/// Takes the client IP and scheme from X-Forwarded-For and X-Forwarded-Proto, only from our own proxy.
/// The login rate limit (SPEC FR-A1) and the security log (FR-L2) need the real client's address.
/// </summary>
/// <remarks>
/// <para>
/// In Azure the API runs beside Nginx in one Container App and has no ingress, so a request reaches it only from
/// Nginx, over the loopback address; in Docker Compose the API's port is not published, so only Nginx
/// reaches it there too. Nginx is where the client is decided: it keeps only the address Azure's public
/// ingress appended, drops what the client sent, and passes one X-Forwarded-For value
/// (frontend/nginx/default.conf.template).
/// </para>
/// <para>
/// The API therefore trusts the headers only from a private address: every private range is listed, as Docker picks
/// its own subnets. Up to two entries are read from the right, so one more private proxy between Nginx and the
/// API would still give the client's address; reading stops at the first address that is not private, so an address the client put in front of its
/// own is never taken. A request from any other address keeps its own IP and scheme.
/// </para>
/// <para>
/// The login rate limit (Auth/LoginRateLimit) reads the IP: if every client looked like one, they would share its
/// counters. So it is checked on the live site after each change to this path, as docs/running.md describes.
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
