using FleetCheck.Application.Auth;
using FleetCheck.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FleetCheck.Infrastructure.Persistence;

/// <summary>
/// Finds the accounts with an email, in every organisation and among platform users, for sign-in only
/// (FR-A1). One of the two places allowed to switch off the tenant filter; the other is
/// <see cref="PlatformQuery"/> (SPEC 7.1 rule 2, CLAUDE.md). Architecture.Tests fails a call anywhere else.
/// </summary>
/// <remarks>
/// Sign-in comes before anyone knows the organisation: the user gives only an email, so the lookup has
/// to search them all. It returns only what checking the password needs (ID, organisation, password
/// hash, status), never the rest of a user's row, and takes no other filter than the email.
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

    [LoggerMessage(Level = LogLevel.Debug, Message = "Sign-in lookup by email across all organisations")]
    private static partial void LogLookup(ILogger logger);
}
