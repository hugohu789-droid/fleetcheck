using System.Security.Cryptography;
using FleetCheck.Application.Auth;
using FleetCheck.Application.Common;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace FleetCheck.Api.Auth;

/// <summary>Sign-in and access tokens (FR-A1, FR-A2): options, the issuer and the JWT bearer handler.</summary>
internal static class AccessTokenSetup
{
    public static IServiceCollection AddAccessTokens(this IServiceCollection services)
    {
        services.AddOptions<JwtOptions>().BindConfiguration(JwtOptions.Section).ValidateOnStart();
        services.AddSingleton<IValidateOptions<JwtOptions>, JwtOptions.Validator>();
        services.AddSingleton<IPostConfigureOptions<JwtOptions>, DevelopmentSigningKey>();

        services.AddSingleton<IAccessTokenIssuer, AccessTokenIssuer>();
        services.AddSingleton<IPasswordHasher<object>, PasswordHasher<object>>();
        services.AddSingleton<IPasswordVerifier, PasswordVerifier>();
        services.AddSingleton<IPasswordHashing, PasswordHashing>();
        services.AddScoped<Login>();
        services.AddScoped<RefreshSession>();
        services.AddScoped<Logout>();
        services.AddScoped<ChangePassword>();
        services.AddScoped<GetSignedInUser>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwt) =>
            {
                // Claims keep the names they have in the token (sub, tenant_id, permission) instead of
                // being renamed to the long WS-Federation URIs.
                bearer.MapInboundClaims = false;

                // The reason a token was refused (expired, bad signature) stays out of the WWW-Authenticate header.
                bearer.IncludeErrorDetails = false;

                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = JwtOptions.Issuer,
                    ValidAudience = JwtOptions.Audience,
                    IssuerSigningKey = new SymmetricSecurityKey(jwt.Value.SigningKeyBytes()),

                    // Only the algorithm the API signs with. A token claiming another one (none, HS512,
                    // RS256 with the key as a public key) is refused before its signature is looked at.
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    RequireSignedTokens = true,
                    ValidateIssuerSigningKey = true,
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    RequireExpirationTime = true,

                    // The default of 5 minutes would stretch a 15-minute token by a third. The API issues
                    // and checks its own tokens, so only small clock differences between replicas matter.
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = ClaimNames.Subject,
                };
            });
        return services;
    }

    /// <summary>
    /// In Development only, when no key is configured: a random key for the life of the process, so that
    /// <c>docker compose up</c> and <c>dotnet run</c> work without a key written in any file. Access tokens
    /// then stop working when the API restarts; a refresh token (stored in the database) gets a new one. Every other environment must configure a key (<see cref="JwtOptions.Validator"/>).
    /// </summary>
    private sealed class DevelopmentSigningKey(IHostEnvironment environment) : IPostConfigureOptions<JwtOptions>
    {
        // One key per process: options may be built more than once, and every build must get the same key.
        private readonly string _key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(JwtOptions.MinimumKeyBytes));

        public void PostConfigure(string? name, JwtOptions options)
        {
            if (environment.IsDevelopment() && string.IsNullOrWhiteSpace(options.SigningKey))
            {
                options.SigningKey = _key;
            }
        }
    }
}
