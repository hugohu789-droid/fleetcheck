using System.Security.Claims;
using FleetCheck.Application.Auth;
using FleetCheck.Application.Common;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace FleetCheck.Api.Auth;

/// <summary>Issues the HS256 access token checked by the JWT bearer handler (Program.cs) (FR-A2).</summary>
internal sealed class AccessTokenIssuer(IOptions<JwtOptions> options, TimeProvider timeProvider) : IAccessTokenIssuer
{
    private readonly JsonWebTokenHandler _handler = new();

    public AccessTokenResponse Issue(Guid userId, Guid? tenantId, IReadOnlyCollection<string> permissions)
    {
        var now = timeProvider.GetUtcNow();
        var expires = now + JwtOptions.Lifetime;

        var claims = new List<Claim>
        {
            new(ClaimNames.Subject, userId.ToString()),
            new(JwtRegisteredClaimNames.Jti, Guid.CreateVersion7().ToString()),
        };

        // A platform user (Super Admin) has no organisation, so the token has no tenant at all
        // (ICurrentTenant is then null and tenant-owned queries throw).
        if (tenantId is { } tenant)
        {
            claims.Add(new Claim(ClaimNames.TenantId, tenant.ToString()));
        }

        claims.AddRange(permissions.Select(p => new Claim(ClaimNames.Permission, p)));

        var token = _handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = JwtOptions.Issuer,
            Audience = JwtOptions.Audience,
            Subject = new ClaimsIdentity(claims),
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expires.UtcDateTime,
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(options.Value.SigningKeyBytes()), SecurityAlgorithms.HmacSha256),
        });

        // The JWT carries whole seconds; the response says the same instant the token does.
        var expiresAt = DateTimeOffset.FromUnixTimeSeconds(expires.ToUnixTimeSeconds());
        return new AccessTokenResponse(token, "Bearer", expiresAt);
    }
}
