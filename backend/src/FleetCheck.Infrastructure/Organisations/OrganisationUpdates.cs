using System.Security.Cryptography;
using FleetCheck.Application.Auth;
using FleetCheck.Application.Authorization;
using FleetCheck.Application.Common;
using FleetCheck.Application.Organisations;
using FleetCheck.Application.Vehicles;
using FleetCheck.Domain.Authorization;
using FleetCheck.Domain.Common;
using FleetCheck.Domain.Tenants;
using FleetCheck.Domain.Users;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace FleetCheck.Infrastructure.Organisations;

/// <summary>
/// The Super Admin's writes of organisations (FR-T1, FR-T5). The organisation's own row has no tenant filter; its
/// users and their refresh tokens are tenant-owned and written inside <see cref="TenantScope.For"/> that organisation.
/// </summary>
internal sealed partial class OrganisationUpdates(
    FleetCheckDbContext db,
    IPasswordHashing hashing,
    TimeProvider time,
    ILogger<OrganisationUpdates> logger) : IOrganisationUpdates
{
    // The database's unique index on lower(email) across every organisation's users (AppUser, remarks).
    private const string _emailIndex = "ux_app_user_lower_email";
    private const string _emailUsed = "This email is already used.";
    private const string _firstAdminEmail = $"{nameof(CreateOrganisationRequest.FirstAdmin)}.{nameof(FirstAdminRequest.Email)}";

    // Letters and digits that cannot be misread for one another (no 0/O, 1/l/I), for a password read off a screen.
    private const string _passwordAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789";
    private const int _passwordLength = 16;
    private const int _revokeAttempts = 3;

    public async Task<(Guid OrganisationId, FirstAdminResponse FirstAdmin)> CreateAsync(CreateOrganisationRequest request, CancellationToken cancellationToken)
    {
        var admin = request.FirstAdmin!; // Required by the validator.
        var email = UserFields.Email(admin.Email!);

        // Email is unique across both user tables (SPEC 3.2). No index spans them, so the platform users are looked up
        // here; the organisation users, in every organisation, are refused by their unique index on save, below.
        if (await db.Set<PlatformUser>().AnyAsync(u => u.Email == email, cancellationToken))
        {
            throw new FieldInvalidException(_firstAdminEmail, _emailUsed);
        }

        var orgAdmin = await db.Set<Role>().SingleAsync(r => r.Code == SystemRoles.OrgAdmin, cancellationToken);
        var temporaryPassword = RandomNumberGenerator.GetString(_passwordAlphabet, _passwordLength);
        var tenant = new Tenant(Details(request));

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        db.Tenants.Add(tenant);
        await db.SaveChangesAsync(cancellationToken);

        // The user is tenant-owned: written inside the new organisation's scope, which sets its tenant_id.
        AppUser user;
        using (TenantScope.For(tenant.Id))
        {
            user = AppUser.WithTemporaryPassword(email, admin.DisplayName!, hashing.Hash(temporaryPassword));
            db.Add(user);
            db.Add(new UserRole(user.Id, orgAdmin));
            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: _emailIndex })
            {
                // An organisation user, in this or any organisation, has the email. The transaction is rolled back
                // when it is disposed, so the organisation is not created either.
                throw new FieldInvalidException(_firstAdminEmail, _emailUsed);
            }
        }

        await transaction.CommitAsync(cancellationToken);
        LogCreated(logger, tenant.Id, user.Id);
        return (tenant.Id, new FirstAdminResponse(user.Id, user.Email, user.DisplayName, temporaryPassword));
    }

    public async Task UpdateAsync(Guid id, UpdateOrganisationRequest request, CancellationToken cancellationToken)
    {
        var tenant = await LoadAsync(id, cancellationToken);
        EnsureVersion(tenant, request.RowVersion!.Value); // Required by the validator.
        tenant.Update(Details(request));
        await SaveVersionedAsync(id, cancellationToken);
    }

    public async Task ChangeStatusAsync(Guid id, ChangeOrganisationStatusRequest request, CancellationToken cancellationToken)
    {
        var tenant = await LoadAsync(id, cancellationToken);
        EnsureVersion(tenant, request.RowVersion!.Value); // Required by the validator.
        var status = ApiCodes.Parse<TenantStatus>(request.Status) ?? throw new ArgumentException($"Unknown status {request.Status}.");
        if (status == tenant.Status)
        {
            throw new FieldInvalidException(nameof(ChangeOrganisationStatusRequest.Status), $"The organisation is already {ApiCodes.Of(status)}.");
        }

        tenant.ChangeStatus(status, OrganisationRules.Clean(request.Reason));

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await SaveVersionedAsync(id, cancellationToken);

        // Suspending or cancelling ends every session of the organisation's users (FR-T1), in the same transaction as
        // the status. A refresh racing with this one may still issue a token after the read below; that token is
        // refused at its own next refresh, because refresh checks the organisation's status (FR-A2). Access tokens
        // already issued run out within 15 minutes, which the spec accepts.
        if (!Tenant.IsOpen(status))
        {
            await RevokeSessionsAsync(id, cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        LogStatusChanged(logger, id, status);
    }

    private async Task RevokeSessionsAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        using var _ = TenantScope.For(tenantId);
        for (var attempt = 1; ; attempt++)
        {
            var tokens = await db.Set<RefreshToken>().Where(t => t.RevokedAt == null).ToListAsync(cancellationToken);
            var now = time.GetUtcNow();
            foreach (var token in tokens)
            {
                token.Revoke(now);
            }

            try
            {
                await db.SaveChangesAsync(cancellationToken);
                return;
            }
            catch (DbUpdateConcurrencyException) when (attempt < _revokeAttempts)
            {
                // A token was rotated or revoked between the read and the save: read them again.
                foreach (var entry in db.ChangeTracker.Entries<RefreshToken>().ToList())
                {
                    entry.State = EntityState.Detached;
                }
            }
            catch (DbUpdateConcurrencyException)
            {
                // Still racing after the last try: the transaction rolls back (the status is not changed), and the
                // Super Admin gets the usual 409 to try again rather than a 500.
                throw new ConflictException("Organisation", tenantId);
            }
        }
    }

    private async Task<Tenant> LoadAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Tenants.SingleOrDefaultAsync(t => t.Id == id, cancellationToken) ?? throw new NotFoundException("Organisation", id);

    /// <summary>
    /// Compared even when nothing changed: a stale copy gets 409 where EF, seeing no change, would save nothing and
    /// answer 200 (as VehicleUpdates).
    /// </summary>
    private void EnsureVersion(Tenant tenant, uint rowVersion)
    {
        if (db.Entry(tenant).Property<uint>(AuditColumns.RowVersion).CurrentValue != rowVersion)
        {
            throw new ConflictException("Organisation", tenant.Id);
        }
    }

    private async Task SaveVersionedAsync(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Another write committed between the load and the save.
            throw new ConflictException("Organisation", id);
        }
    }

    // Trimmed, blank optional text as null; the validator has checked every field.
    private static OrganisationDetails Details(IOrganisationFields r) => new(
        r.TradingName!.Trim(),
        r.LegalName!.Trim(),
        OrganisationRules.Clean(r.Nzbn),
        OrganisationRules.Clean(r.GstNumber),
        r.JurisdictionCode!,
        r.TimeZone!,
        r.Currency!,
        OrganisationRules.Clean(r.InternalNotes),
        new OrganisationContact(r.PrimaryContact!.Name!.Trim(), r.PrimaryContact.Email!.Trim(), OrganisationRules.Clean(r.PrimaryContact.Phone)),
        r.BillingEmail!.Trim(),
        Address(r.PhysicalAddress!),
        r.PostalAddress is null ? null : Address(r.PostalAddress));

    private static OrganisationAddress Address(AddressRequest a) => new(
        a.Line1!.Trim(),
        OrganisationRules.Clean(a.Line2),
        a.City!.Trim(),
        OrganisationRules.Clean(a.Region),
        a.Postcode!.Trim(),
        a.Country!);

    [LoggerMessage(Level = LogLevel.Information, Message = "Organisation {TenantId} created with its first Org Admin {UserId}")]
    private static partial void LogCreated(ILogger logger, Guid tenantId, Guid userId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Organisation {TenantId} set to {Status}")]
    private static partial void LogStatusChanged(ILogger logger, Guid tenantId, TenantStatus status);
}
