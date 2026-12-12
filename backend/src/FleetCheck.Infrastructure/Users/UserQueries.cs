using FleetCheck.Application.Users;
using FleetCheck.Application.Vehicles;
using FleetCheck.Domain.Authorization;
using FleetCheck.Domain.Logs;
using FleetCheck.Domain.Users;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FleetCheck.Infrastructure.Users;

/// <summary>
/// Every query here runs through the tenant filter (SPEC 7.1 rule 2): <c>app_user</c> and <c>user_role</c> are
/// both tenant-owned, so another organisation's users are neither listed, counted nor found.
/// </summary>
internal sealed class UserQueries(FleetCheckDbContext db) : IUsers
{
    public async Task<(IReadOnlyList<UserResponse> Items, int Total)> ListAsync(UserListQuery query, int skip, int take, CancellationToken cancellationToken)
    {
        var users = db.Set<AppUser>().AsNoTracking();
        if (ApiCodes.Parse<UserStatus>(query.Status) is { } status)
        {
            users = users.Where(u => u.Status == status);
        }

        if (query.Role is { } role)
        {
            users = users.Where(u => db.Set<UserRole>()
                .Join(db.Set<Role>(), ur => ur.RoleId, r => r.Id, (ur, r) => new { ur.AppUserId, r.Code })
                .Any(x => x.AppUserId == u.Id && x.Code == role));
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = $"%{EscapeLike(query.Search.Trim())}%";
            users = users.Where(u => EF.Functions.ILike(u.DisplayName, pattern, "\\") || EF.Functions.ILike(u.Email, pattern, "\\"));
        }

        // The count and the page are two queries with no transaction between them: a user added in between can make
        // the total one off for that answer, which is acceptable for a list (no write depends on it).
        var total = await users.CountAsync(cancellationToken);

        // Email is unique, so it ends every order: the order is total and pages neither overlap nor skip a user.
        var rows = users.Select(Project());
        var descending = query.Sort.StartsWith('-');
        var ordered = query.Sort.TrimStart('-') switch
        {
            "email" => descending ? rows.OrderByDescending(r => r.Email) : rows.OrderBy(r => r.Email),
            // Never signed in sorts as the oldest: last when newest first, first when oldest first.
            "lastSignedInAt" => descending
                ? rows.OrderBy(r => r.LastSignedInAt == null).ThenByDescending(r => r.LastSignedInAt).ThenBy(r => r.Email)
                : rows.OrderBy(r => r.LastSignedInAt != null).ThenBy(r => r.LastSignedInAt).ThenBy(r => r.Email),
            _ => descending
                ? rows.OrderByDescending(r => r.DisplayName).ThenBy(r => r.Email)
                : rows.OrderBy(r => r.DisplayName).ThenBy(r => r.Email),
        };

        var page = await ordered.Skip(skip).Take(take).ToListAsync(cancellationToken);
        return (await WithRolesAsync(page, cancellationToken), total);
    }

    public async Task<UserResponse?> FindAsync(Guid id, CancellationToken cancellationToken)
    {
        var row = await db.Set<AppUser>()
            .AsNoTracking()
            .Where(u => u.Id == id)
            .Select(Project())
            .SingleOrDefaultAsync(cancellationToken);

        return row is null ? null : (await WithRolesAsync([row], cancellationToken))[0];
    }

    // FR-U1's "last signed in at" is read from the security log's successful sign-ins (FR-L2), not stored on the user:
    // writing it at each sign-in would make every sign-in an update of the user row (an audit row each time, and a
    // concurrent edit of the user refused as stale). A correlated subquery, on the log's (tenant_id, app_user_id) index.
    private System.Linq.Expressions.Expression<Func<AppUser, Row>> Project() => u => new Row
    {
        Id = u.Id,
        Email = u.Email,
        DisplayName = u.DisplayName,
        Phone = u.Phone,
        JobTitle = u.JobTitle,
        Status = u.Status,
        IsDemo = u.IsDemo,
        MustChangePassword = u.MustChangePassword,
        LastSignedInAt = db.Set<SecurityLogEntry>()
            .Where(l => l.AppUserId == u.Id && l.Event == SecurityEventType.SignInSucceeded)
            .Max(l => (DateTimeOffset?)l.OccurredAt),
        DisabledAt = u.DisabledAt,
        RowVersion = EF.Property<uint>(u, AuditColumns.RowVersion),
    };

    private async Task<IReadOnlyList<UserResponse>> WithRolesAsync(List<Row> rows, CancellationToken cancellationToken)
    {
        var ids = rows.Select(r => r.Id).ToList();
        var roles = await db.Set<UserRole>()
            .AsNoTracking()
            .Where(ur => ids.Contains(ur.AppUserId))
            .Join(db.Set<Role>(), ur => ur.RoleId, r => r.Id, (ur, r) => new { ur.AppUserId, r.Code })
            .ToListAsync(cancellationToken);

        return rows
            .Select(r => new UserResponse(
                r.Id,
                r.Email,
                r.DisplayName,
                r.Phone,
                r.JobTitle,
                ApiCodes.Of(r.Status),
                roles.Where(x => x.AppUserId == r.Id).Select(x => x.Code).Order(StringComparer.Ordinal).ToList(),
                r.IsDemo,
                r.MustChangePassword,
                r.LastSignedInAt,
                r.DisabledAt,
                r.RowVersion))
            .ToList();
    }

    // LIKE's own characters, and its escape, matched as typed.
    private static string EscapeLike(string value) =>
        value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal);

    // Settable properties, not a positional record: EF Core can sort by members it projected into this way.
    private sealed class Row
    {
        public Guid Id { get; init; }

        public string Email { get; init; } = null!;

        public string DisplayName { get; init; } = null!;

        public string? Phone { get; init; }

        public string? JobTitle { get; init; }

        public UserStatus Status { get; init; }

        public bool IsDemo { get; init; }

        public bool MustChangePassword { get; init; }

        public DateTimeOffset? LastSignedInAt { get; init; }

        public DateTimeOffset? DisabledAt { get; init; }

        public uint RowVersion { get; init; }
    }
}
