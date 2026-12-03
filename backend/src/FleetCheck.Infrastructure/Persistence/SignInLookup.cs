using FleetCheck.Application.Auth;
using FleetCheck.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FleetCheck.Infrastructure.Persistence;

/// <summary>
/// Sign-in lookups in every organisation and among platform users: accounts by email (FR-A1), and refresh
/// tokens by hash (FR-A2). One of the two places allowed to switch off the tenant filter; the other is
/// <see cref="PlatformQuery"/> (SPEC 7.1 rule 2, CLAUDE.md). Architecture.Tests fails a call anywhere else.
/// </summary>
/// <remarks>
/// Sign-in and refresh come before anyone knows the organisation: the user gives only an email, or the
/// browser only the refresh cookie, so the lookup has to search them all. It returns only what the next
/// step needs (for an account: ID, organisation, password hash, status; for a token: ID, user,
/// organisation, family, expiry, revoked), never the rest of a row, and takes no other filter than the
/// email or the hash. Everything done with the result runs inside that organisation's tenant scope.
/// </remarks>
internal sealed partial class SignInLookup(FleetCheckDbContext db, ILogger<SignInLookup> logger)
{
    /// <param name="normalisedEmail">Trimmed and lower case.</param>
    /// <returns>Every match: one normally, none for an unknown email, two if both tables have the email.</returns>
    public async Task<IReadOnlyList<SignInAccount>> FindByEmailAsync(string normalisedEmail, CancellationToken cancellationToken)
    {
        // Debug, not Information: anyone can try to sign in, so an Information line per attempt would
        // flood the log. PlatformQuery's Super Admin reads are logged separately.
        LogLookup(logger);

        // These queries run in PostgreSQL, not .NET, so the culture rules do not apply. Npgsql translates
        // ToLower() to lower(email), which the unique indexes ux_app_user_lower_email and
        // ux_platform_user_lower_email cover (docs/database.md). ToLowerInvariant(), ToLower(culture) and
        // string.Equals with a StringComparison, which CA1304, CA1311 and CA1862 ask for, are not translated.
#pragma warning disable CA1304, CA1311, CA1862
        var appUsers = await db.Set<AppUser>()
            .IgnoreQueryFilters([FleetCheckDbContext.TenantFilter])
            .AsNoTracking()
            .Where(u => u.Email.ToLower() == normalisedEmail)
            .Select(u => new SignInAccount(u.Id, u.TenantId, u.PasswordHash, u.Status == UserStatus.Active))
            .ToListAsync(cancellationToken);

        var platformUsers = await db.Set<PlatformUser>()
            .AsNoTracking()
            .Where(u => u.Email.ToLower() == normalisedEmail)
            .Select(u => new SignInAccount(u.Id, null, u.PasswordHash, u.Status == UserStatus.Active))
            .ToListAsync(cancellationToken);
#pragma warning restore CA1304, CA1311, CA1862

        return [.. appUsers, .. platformUsers];
    }

    /// <param name="tokenHash">The SHA-256 hash of the cookie's value, as stored.</param>
    /// <returns>The one token with this hash, or null. Hashes are unique in each table; a match in both is refused.</returns>
    public async Task<RefreshTokenMatch?> FindRefreshTokenByHashAsync(string tokenHash, CancellationToken cancellationToken)
    {
        LogRefreshLookup(logger);

        // ux_refresh_token_token_hash covers this, the one index on refresh_token that does not start with
        // tenant_id (docs/database.md, exceptions).
        var organisationTokens = await db.Set<RefreshToken>()
            .IgnoreQueryFilters([FleetCheckDbContext.TenantFilter])
            .AsNoTracking()
            .Where(t => t.TokenHash == tokenHash)
            .Select(t => new RefreshTokenMatch(t.Id, t.AppUserId, t.TenantId, t.FamilyId, t.ExpiresAt, t.RevokedAt != null))
            .ToListAsync(cancellationToken);

        var platformTokens = await db.Set<PlatformRefreshToken>()
            .AsNoTracking()
            .Where(t => t.TokenHash == tokenHash)
            .Select(t => new RefreshTokenMatch(t.Id, t.PlatformUserId, null, t.FamilyId, t.ExpiresAt, t.RevokedAt != null))
            .ToListAsync(cancellationToken);

        // 256 random bits make a match in both tables practically impossible; if it happens, refuse rather than guess.
        List<RefreshTokenMatch> matches = [.. organisationTokens, .. platformTokens];
        return matches.Count == 1 ? matches[0] : null;
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Sign-in lookup by refresh token hash across all organisations")]
    private static partial void LogRefreshLookup(ILogger logger);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Sign-in lookup by email across all organisations")]
    private static partial void LogLookup(ILogger logger);
}
