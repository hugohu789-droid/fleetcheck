using FleetCheck.Application.Users;
using FleetCheck.Domain.Authorization;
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
    public async Task<(IReadOnlyList<UserResponse> Items, int Total)> ListAsync(int skip, int take, CancellationToken cancellationToken)
    {
        // The count and the page are two queries with no transaction between them: a user added in between can make
        // the total one off for that answer, which is acceptable for a list (no write depends on it).
        var total = await db.Set<AppUser>().CountAsync(cancellationToken);

        // Name, then email, then ID: email is unique, so the order is total and pages neither overlap nor skip a user.
        var page = await db.Set<AppUser>()
            .AsNoTracking()
            .OrderBy(u => u.DisplayName)
            .ThenBy(u => u.Email)
            .ThenBy(u => u.Id)
            .Skip(skip)
            .Take(take)
            .Select(u => new Row(u.Id, u.Email, u.DisplayName, u.Status, u.IsDemo, EF.Property<uint>(u, AuditColumns.RowVersion)))
            .ToListAsync(cancellationToken);

        return (await WithRolesAsync(page, cancellationToken), total);
    }

    public async Task<UserResponse?> FindAsync(Guid id, CancellationToken cancellationToken)
    {
        var row = await db.Set<AppUser>()
            .AsNoTracking()
            .Where(u => u.Id == id)
            .Select(u => new Row(u.Id, u.Email, u.DisplayName, u.Status, u.IsDemo, EF.Property<uint>(u, AuditColumns.RowVersion)))
            .SingleOrDefaultAsync(cancellationToken);

        return row is null ? null : (await WithRolesAsync([row], cancellationToken))[0];
    }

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
                r.Status.ToString(),
                roles.Where(x => x.AppUserId == r.Id).Select(x => x.Code).Order(StringComparer.Ordinal).ToList(),
                r.IsDemo,
                r.RowVersion))
            .ToList();
    }

    private sealed record Row(Guid Id, string Email, string DisplayName, UserStatus Status, bool IsDemo, uint RowVersion);
}
