using FleetCheck.Application.Common;
using FleetCheck.Domain.Tenants;
using FleetCheck.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace FleetCheck.Infrastructure.Persistence;

/// <summary>
/// Demo accounts cannot delete organisations or users (FR-A4, <see cref="DemoAccountRules.EnsureMayDelete"/>).
/// Checked on every save that deletes a <see cref="Tenant"/>, <see cref="AppUser"/> or <see cref="PlatformUser"/>,
/// so any delete written later goes through the rule without having to call it.
/// </summary>
/// <remarks>
/// The actor is the signed-in user. With nobody signed in (start-up, jobs) there is no actor and nothing to
/// refuse. A Super Admin is a platform user even inside an organisation's scope (PlatformQuery), so the
/// platform table is checked first; an organisation user is looked up through the tenant filter.
/// </remarks>
internal sealed class DemoDeleteInterceptor(ICurrentUser currentUser, ICurrentTenant currentTenant) : SaveChangesInterceptor
{
    // The synchronous save queries synchronously: blocking on the asynchronous queries is banned.
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        if (ActorToCheck(eventData.Context) is { } actorId)
        {
            var actor = PlatformActor(eventData.Context!, actorId).SingleOrDefault()
                ?? (currentTenant.TenantId is null ? null : AppActor(eventData.Context!, actorId).SingleOrDefault());
            Enforce(actor);
        }

        return result;
    }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (ActorToCheck(eventData.Context) is { } actorId)
        {
            var actor = await PlatformActor(eventData.Context!, actorId).SingleOrDefaultAsync(cancellationToken)
                ?? (currentTenant.TenantId is null ? null : await AppActor(eventData.Context!, actorId).SingleOrDefaultAsync(cancellationToken));
            Enforce(actor);
        }

        return result;
    }

    // The signed-in user's ID when this save deletes an organisation or a user; otherwise null, nothing to check.
    private Guid? ActorToCheck(DbContext? context) =>
        context is not null && currentUser.UserId is { } actorId && DeletesAccountsOrOrganisations(context) ? actorId : null;

    private static IQueryable<IUserAccount> PlatformActor(DbContext context, Guid actorId) =>
        context.Set<PlatformUser>().AsNoTracking().Where(u => u.Id == actorId);

    // Through the tenant filter, in the current organisation.
    private static IQueryable<IUserAccount> AppActor(DbContext context, Guid actorId) =>
        context.Set<AppUser>().AsNoTracking().Where(u => u.Id == actorId);

    // An actor that is not found is allowed, deliberately: inside a request the signed-in user is always found
    // (CurrentTenant refuses a scope for another organisation), so this is only code outside a request that has
    // a user ID but no account to check, and the rule is about what a demo account may do.
    private static void Enforce(IUserAccount? actor)
    {
        if (actor is not null)
        {
            DemoAccountRules.EnsureMayDelete(actor);
        }
    }

    private static bool DeletesAccountsOrOrganisations(DbContext context) =>
        context.ChangeTracker.Entries().Any(e =>
            e.State == EntityState.Deleted && e.Entity is Tenant or AppUser or PlatformUser);
}
