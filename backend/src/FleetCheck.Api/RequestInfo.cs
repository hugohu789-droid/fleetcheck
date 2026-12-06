using System.Net;
using System.Text;
using FleetCheck.Application.Logs;
using FleetCheck.Domain.Logs;

namespace FleetCheck.Api;

/// <summary>The client address and user agent of the current request, for the security log (SPEC FR-L2).</summary>
internal sealed class RequestInfo(IHttpContextAccessor httpContextAccessor) : IRequestInfo
{
    // Read after UseForwardedHeaders (first in Program.cs), which replaces the connection's address with the client
    // our own proxy names, and only for a request from our proxy (ForwardedHeadersSetup).
    public IPAddress? ClientIp => httpContextAccessor.HttpContext?.Connection.RemoteIpAddress is { } address
        ? address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address
        : null;

    public string? UserAgent => UserAgentText.Normalise(httpContextAccessor.HttpContext?.Request.Headers.UserAgent.ToString());
}

/// <summary>
/// The user agent as stored (SPEC FR-L2: as sent, cut to 512 characters), in a form PostgreSQL always accepts.
/// </summary>
/// <remarks>
/// It departs from "as sent" in one way: control characters, tab included, are removed. A NUL fails the INSERT,
/// and the row of a right-password change is saved in the change's transaction, so a caller could otherwise make
/// a right guess fail and learn from that that it was right. An unpaired surrogate, which strict UTF-8 refuses,
/// becomes U+FFFD, and the cut never splits a surrogate pair.
/// </remarks>
internal static class UserAgentText
{
    public static string? Normalise(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        var text = new StringBuilder(Math.Min(value.Length, SecurityEventReasons.UserAgentMaxLength));
        // EnumerateRunes gives U+FFFD for each unpaired surrogate.
        foreach (var rune in value.EnumerateRunes())
        {
            if (Rune.IsControl(rune))
            {
                continue;
            }

            if (text.Length + rune.Utf16SequenceLength > SecurityEventReasons.UserAgentMaxLength)
            {
                break;
            }

            text.Append(rune.ToString());
        }

        return text.Length == 0 ? null : text.ToString();
    }
}
