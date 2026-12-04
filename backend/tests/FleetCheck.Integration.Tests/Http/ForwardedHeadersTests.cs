using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace FleetCheck.Integration.Tests.Http;

/// <summary>
/// Forwarded headers (I1 task; needed by the login rate limit, SPEC FR-A1, and the security log, FR-L2):
/// the API takes the client IP and scheme from X-Forwarded-For and X-Forwarded-Proto only when the request
/// comes from our own proxy. In Azure only Nginx reaches the API (internal ingress), through the
/// environment's private network; Nginx sends one X-Forwarded-For value, the client it trusted
/// (frontend/nginx/default.conf.template). The internal ingress may append Nginx's own address.
/// </summary>
public sealed class ForwardedHeadersTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private static readonly IPAddress _ourProxy = IPAddress.Parse("10.1.2.3");

    [Fact]
    public async Task ARequestFromOurProxyTakesTheClientIpAndScheme()
    {
        var seen = await SendAsync(_ourProxy, forwardedFor: "203.0.113.7", forwardedProto: "https");

        Assert.Equal(IPAddress.Parse("203.0.113.7"), seen.RemoteIp);
        Assert.Equal("https", seen.Scheme);
    }

    [Fact]
    public async Task NginxsOwnAddressAppendedByTheInternalIngressIsSkipped()
    {
        // How Azure's internal ingress treats these headers is not documented: this models it appending to
        // X-Forwarded-For and passing X-Forwarded-Proto on. If it overwrites the scheme instead, the API sees
        // http in Azure (ForwardedHeadersSetup remarks); this test then only shows what the API does with
        // headers it is given.
        var seen = await SendAsync(_ourProxy, forwardedFor: "203.0.113.7, 10.1.2.4", forwardedProto: "https");

        Assert.Equal(IPAddress.Parse("203.0.113.7"), seen.RemoteIp);
        Assert.Equal("https", seen.Scheme);
    }

    [Theory]
    [InlineData("10.1.2.3")]
    [InlineData("172.16.5.6")]
    [InlineData("192.168.7.8")]
    [InlineData("100.100.1.2")] // Shared address space: may be what Azure's internal ingress connects from.
    [InlineData("127.0.0.1")]
    [InlineData("fd12:3456::1")]
    [InlineData("::1")]
    [InlineData("::ffff:10.1.2.3")] // An IPv4 address as Kestrel may report it, mapped to IPv6.
    public async Task EveryPrivateRangeCountsAsOurProxy(string peer)
    {
        var seen = await SendAsync(IPAddress.Parse(peer), forwardedFor: "203.0.113.7", forwardedProto: "https");

        Assert.Equal(IPAddress.Parse("203.0.113.7"), seen.RemoteIp);
    }

    [Fact]
    public async Task ARequestNotFromOurProxyKeepsItsOwnAddressAndScheme()
    {
        var caller = IPAddress.Parse("198.51.100.9");

        var seen = await SendAsync(caller, forwardedFor: "203.0.113.7", forwardedProto: "https");

        Assert.Equal(caller, seen.RemoteIp);
        Assert.Equal("http", seen.Scheme);
    }

    [Theory]
    [InlineData("192.0.2.66, 203.0.113.7")] // A public address the client put in front of its own.
    [InlineData("10.9.9.9, 203.0.113.7, 10.1.2.4")] // A private one, to look like another proxy.
    public async Task AddressesToTheLeftOfThePublicClientAreNotTrusted(string forwardedFor)
    {
        var seen = await SendAsync(_ourProxy, forwardedFor, forwardedProto: "https");

        Assert.Equal(IPAddress.Parse("203.0.113.7"), seen.RemoteIp);
    }

    [Fact]
    public async Task AtMostTwoEntriesAreReadWhenTheClientItselfIsPrivate()
    {
        // Nginx sends one value; with the entry the internal ingress may append, that is two. If more ever
        // arrive and the client's own address is private (as Docker's gateway is under Compose), reading
        // would not stop at it, so the limit keeps anything further left out.
        var seen = await SendAsync(_ourProxy, forwardedFor: "203.0.113.99, 172.18.0.1, 10.1.2.4", forwardedProto: "http");

        Assert.Equal(IPAddress.Parse("172.18.0.1"), seen.RemoteIp);
    }

    // Sends GET /api/health from the given peer address and returns the client IP and scheme the
    // request had after the API's middleware ran (the forwarded-headers middleware changes them in place).
    private async Task<(IPAddress? RemoteIp, string Scheme)> SendAsync(IPAddress peer, string forwardedFor, string forwardedProto)
    {
        var seen = new SeenRequest();
        await using var factory = new ApiFactory(postgres.ConnectionString);
        using var server = factory.WithWebHostBuilder(builder => builder.ConfigureServices(
            services => services.AddSingleton<IStartupFilter>(new CaptureAfterPipeline(seen)))).Server;

        var context = await server.SendAsync(c =>
        {
            c.Connection.RemoteIpAddress = peer;
            c.Request.Method = HttpMethods.Get;
            c.Request.Scheme = "http";
            c.Request.Path = "/api/health";
            c.Request.Headers["X-Forwarded-For"] = forwardedFor;
            c.Request.Headers["X-Forwarded-Proto"] = forwardedProto;
        });

        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
        return (seen.RemoteIp, seen.Scheme!);
    }

    private sealed class SeenRequest
    {
        public IPAddress? RemoteIp { get; set; }

        public string? Scheme { get; set; }
    }

    // Reads the request when the response starts, so after the API's own middleware has run. Not after
    // `await next`: TestServer's SendAsync can return once the response is written, before that code runs,
    // and the test would then read nothing (seen as a rare failure in a full run).
    private sealed class CaptureAfterPipeline(SeenRequest seen) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, nextMiddleware) =>
            {
                context.Response.OnStarting(() =>
                {
                    seen.RemoteIp = context.Connection.RemoteIpAddress;
                    seen.Scheme = context.Request.Scheme;
                    return Task.CompletedTask;
                });
                return nextMiddleware(context);
            });
            next(app);
        };
    }
}
