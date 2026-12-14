using System.Data.Common;
using FleetCheck.Application.Auth;
using FleetCheck.Application.Common;
using FleetCheck.Application.Compliance;
using FleetCheck.Application.Demo;
using FleetCheck.Application.Files;
using FleetCheck.Domain.Attachments;
using FleetCheck.Domain.Authorization;
using FleetCheck.Domain.Compliance;
using FleetCheck.Domain.Drivers;
using FleetCheck.Domain.LogEntries;
using FleetCheck.Domain.Tenants;
using FleetCheck.Domain.Todos;
using FleetCheck.Domain.Users;
using FleetCheck.Domain.Vehicles;
using FleetCheck.Infrastructure.Persistence;
using FleetCheck.Infrastructure.Roles;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FleetCheck.Infrastructure.Demo;

/// <summary>
/// Writes the demo organisations and accounts (FR-A4), and the demo organisations' vehicles (specs/demo-data.md); see
/// <see cref="IDemoSeeder"/>.
/// </summary>
/// <remarks>
/// <para>
/// A separate seeder, not a migration, so the demo data can be reset later (I6) without touching the schema
/// (docs/database.md, Seed data). The organisations and accounts are written everything or nothing, in one
/// transaction, and only when no organisation user has a demo account's email yet: the seed is one transaction, so one of them found means the
/// whole seed is there. Organisation users are tenant-owned, so each organisation is read inside its own tenant
/// scope, with the filter on, and the read gives only whether such a row exists (as FleetAdminCreator).
/// No platform user is seeded (FR-A4): earlier versions seeded a public Super Admin, which
/// DemoSuperAdminRetirement now disables; on a database that has it, demo accounts are there too, so this skips.
/// </para>
/// <para>
/// Emails are unique across both user tables (SPEC 3.2). Among organisation users the unique index on
/// lower(email) covers every organisation, so a second replica seeding at the same moment fails the save and
/// rolls the whole seed back. The emails are checked against platform_user first.
/// </para>
/// <para>
/// The vehicles come after, in a separate transaction per demo organisation, at every start that finds them missing,
/// older than 7 days, an older version of the set or changed by a visitor (SeedVehiclesAsync), so one organisation can
/// be reseeded while the other's fails.
/// </para>
/// <para>
/// Database errors are logged and the API starts without the demo data, as the cleanup job does; the next
/// start tries again.
/// </para>
/// </remarks>
internal sealed partial class DemoSeeder(
    FleetCheckDbContext db,
    IPasswordHashing hashing,
    TimeProvider time,
    IBusinessDate businessDate,
    IComplianceRecalculation recalculation,
    IFileStore fileStore,
    ILogger<DemoSeeder> logger)
    : IDemoSeeder
{
    // How long a seed of the demo vehicles lasts before the next start writes it again (specs/demo-data.md, Data).
    internal static readonly TimeSpan VehicleSeedLifetime = TimeSpan.FromDays(7);

    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(db.Database.GetConnectionString()))
        {
            LogNoConnectionString(logger);
            return;
        }

        try
        {
            await SeedOrSkipAsync(cancellationToken);
            await AddMissingAccountsAsync(cancellationToken);
            await FillOrganisationDetailsAsync(cancellationToken);
            await SeedVehiclesAsync(cancellationToken);
        }
        catch (Exception exception) when (IsDatabaseError(exception))
        {
            LogFailed(logger, exception);
            db.ChangeTracker.Clear();
        }
    }

    private static bool IsDatabaseError(Exception exception) =>
        exception is DbException or DbUpdateException || exception is InvalidOperationException { InnerException: DbException };

    private async Task SeedOrSkipAsync(CancellationToken cancellationToken)
    {
        var emails = DemoAccounts.All.Select(a => a.Email).ToList();
        if (await AnyOrganisationUserHasAsync(emails, cancellationToken))
        {
            LogAlreadySeeded(logger);
            return;
        }

        var taken = await db.Set<PlatformUser>().AsNoTracking()
            .Where(u => emails.Contains(u.Email))
            .Select(u => u.Email)
            .ToListAsync(cancellationToken);
        if (taken.Count > 0)
        {
            LogEmailTaken(logger, taken.Count);
            return;
        }

        var passwordHash = hashing.Hash(DemoAccounts.Password);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        foreach (var organisation in DemoAccounts.All.GroupBy(a => a.Organisation))
        {
            var tenant = new Tenant(organisation.Key);
            db.Tenants.Add(tenant);
            await db.SaveChangesAsync(cancellationToken);

            // The users are tenant-owned: written inside their organisation's scope, which sets tenant_id.
            using (TenantScope.For(tenant.Id))
            {
                var roles = await db.CopyRoleTemplatesAsync(cancellationToken);
                foreach (var account in organisation)
                {
                    var user = new AppUser(account.Email, account.DisplayName, passwordHash, isDemo: true);
                    db.Add(user);
                    db.Add(new UserRole(user.Id, roles[account.RoleCode]));
                }

                await db.SaveChangesAsync(cancellationToken);
            }
        }

        await transaction.CommitAsync(cancellationToken);
        LogSeeded(logger, DemoAccounts.All.Count);
    }

    // A demo account added to the list after a database was seeded (the Driver), written into its organisation, found by
    // the other demo accounts in it as SeedVehiclesAsync finds it. Skipped when the email is taken, or when the
    // organisation has no copy of the role's template. Never touches an account that is there.
    private async Task AddMissingAccountsAsync(CancellationToken cancellationToken)
    {
        var tenantIds = await db.Tenants.AsNoTracking().Select(t => t.Id).ToListAsync(cancellationToken);
        foreach (var organisation in DemoAccounts.All.GroupBy(a => a.Organisation))
        {
            var emails = organisation.Select(a => a.Email).ToList();
            foreach (var tenantId in tenantIds)
            {
                List<string> present;
                using (TenantScope.For(tenantId))
                {
                    present = await db.Set<AppUser>().Where(u => u.IsDemo && emails.Contains(u.Email)).Select(u => u.Email).ToListAsync(cancellationToken);
                }

                if (present.Count == 0)
                {
                    continue;
                }

                foreach (var account in organisation.Where(a => !present.Contains(a.Email)))
                {
                    if (await AnyOrganisationUserHasAsync([account.Email], cancellationToken)
                        || await db.Set<PlatformUser>().AnyAsync(u => u.Email == account.Email, cancellationToken))
                    {
                        LogEmailTaken(logger, 1);
                        continue;
                    }

                    using (TenantScope.For(tenantId))
                    {
                        var role = await db.Set<OrganisationRole>().SingleOrDefaultAsync(r => r.Code == account.RoleCode, cancellationToken);
                        if (role is null)
                        {
                            continue;
                        }

                        var user = new AppUser(account.Email, account.DisplayName, hashing.Hash(DemoAccounts.Password), isDemo: true);
                        db.Add(user);
                        db.Add(new UserRole(user.Id, role));
                        await db.SaveChangesAsync(cancellationToken);
                    }

                    LogSeeded(logger, 1);
                }
            }
        }
    }

    // The vehicles of each demo organisation (DemoVehicles, specs/demo-data.md), with dates counted from the
    // organisation's today. Written when the organisation has no seeded vehicles yet (also a database seeded before
    // vehicles existed) or fewer than the current set (an older version), and written again when the last seed is
    // more than 7 days old, so the live site does not drift into everything overdue. Only an organisation holding one
    // of its group's demo accounts (is_demo) qualifies, so no other organisation is ever touched. Each organisation is found by its demo accounts, read inside its own tenant
    // scope, and replaced in one transaction: a failure keeps the old vehicles.
    private async Task SeedVehiclesAsync(CancellationToken cancellationToken)
    {
        var tenantIds = await db.Tenants.AsNoTracking().Select(t => t.Id).ToListAsync(cancellationToken);
        foreach (var organisation in DemoAccounts.All.GroupBy(a => a.Organisation))
        {
            var emails = organisation.Select(a => a.Email).ToList();
            foreach (var tenantId in tenantIds)
            {
                using (TenantScope.For(tenantId))
                {
                    if (!await db.Set<AppUser>().AnyAsync(u => u.IsDemo && emails.Contains(u.Email), cancellationToken)
                        || (await IsCurrentSeedAsync(organisation.Key, cancellationToken) && !await ChangedByAVisitorAsync(cancellationToken)))
                    {
                        continue;
                    }

                    await ReplaceVehiclesAsync(organisation.Key, cancellationToken);
                }
            }
        }
    }

    // The demo organisations were written before the organisation fields existed (FR-T1): their details are filled in
    // once, when the legal name is still empty, so the Super Admin's organisation page and edit form have every
    // required field. Invented details; the emails are on the shared accounts' test domain. Never changes details the
    // Super Admin has set since.
    private async Task FillOrganisationDetailsAsync(CancellationToken cancellationToken)
    {
        var tenants = await db.Tenants.Where(t => t.LegalName == null).ToListAsync(cancellationToken);
        foreach (var tenant in tenants)
        {
            foreach (var organisation in DemoAccounts.All.GroupBy(a => a.Organisation))
            {
                var emails = organisation.Select(a => a.Email).ToList();
                bool isThisOne;
                using (TenantScope.For(tenant.Id))
                {
                    isThisOne = await db.Set<AppUser>().AnyAsync(u => u.IsDemo && emails.Contains(u.Email), cancellationToken);
                }

                if (isThisOne)
                {
                    tenant.Update(DemoOrganisationDetails(organisation.Key, tenant.TimeZone));
                }
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    internal static OrganisationDetails DemoOrganisationDetails(string name, string timeZone)
    {
        var slug = name.ToLowerInvariant().Replace(' ', '-');
        var address = name == DemoAccounts.OrganisationA
            ? new OrganisationAddress("12 Kauri Street", null, "Auckland", "Auckland", "1010", "NZ")
            : new OrganisationAddress("8 Harbour Road", null, "Wellington", "Wellington", "6011", "NZ");
        return new OrganisationDetails(
            name,
            $"{name} Limited",
            Nzbn: null,
            GstNumber: null,
            Jurisdictions.NewZealand,
            timeZone,
            "NZD",
            InternalNotes: "Shared test organisation (FR-A4).",
            new OrganisationContact($"{name} contact", $"contact.{slug}@{DemoAccounts.Domain}", null),
            $"billing.{slug}@{DemoAccounts.Domain}",
            address,
            PostalAddress: null);
    }

    // Whether a visitor changed the organisation's demo data since its last seed (specs/demo-data.md, Data): a vehicle,
    // record, reading, log entry, file, to-do, driver or assignment written by a signed-in user carries them in created_by or updated_by. The seed and the
    // daily job write with nobody signed in, and the reseed deletes every one of these rows, so any such row is a
    // change since the last seed. Nothing written with nobody signed in clears a visitor's stamp: the recalculation
    // never writes the vehicle row, and a to-do a person closed is not changed again.
    private async Task<bool> ChangedByAVisitorAsync(CancellationToken cancellationToken) =>
        await ByAVisitor(db.Set<Vehicle>()).AnyAsync(cancellationToken)
        || await ByAVisitor(db.Set<ComplianceRecord>()).AnyAsync(cancellationToken)
        || await ByAVisitor(db.Set<OdometerReading>()).AnyAsync(cancellationToken)
        || await ByAVisitor(db.Set<LogEntry>()).AnyAsync(cancellationToken)
        || await ByAVisitor(db.Set<Attachment>()).AnyAsync(cancellationToken)
        || await ByAVisitor(db.Set<Todo>()).AnyAsync(cancellationToken)
        || await ByAVisitor(db.Set<Driver>()).AnyAsync(cancellationToken)
        || await ByAVisitor(db.Set<VehicleAssignment>()).AnyAsync(cancellationToken);

    private static IQueryable<T> ByAVisitor<T>(IQueryable<T> rows) where T : class =>
        rows.Where(r => EF.Property<Guid?>(r, AuditColumns.CreatedBy) != null || EF.Property<Guid?>(r, AuditColumns.UpdatedBy) != null);

    // Whether the organisation holds the current demo set, seeded within the lifetime. A seeded vehicle is one written
    // with nobody signed in (created_by null); vehicles added by a visitor have their author. The newest seeded
    // vehicle's created_at is when the organisation was last seeded. Fewer seeded vehicles than the current set means
    // an older version of the demo data (task 1 wrote three each), which is replaced at once. The count, not the
    // plates, is compared: a visitor may edit a seeded vehicle's plate, but cannot add a seeded vehicle or delete one.
    // The same goes for the drivers, and their licences, which a database seeded before they existed has none of.
    private async Task<bool> IsCurrentSeedAsync(string organisation, CancellationToken cancellationToken)
    {
        var seeded = await db.Set<Vehicle>()
            .Where(v => EF.Property<Guid?>(v, AuditColumns.CreatedBy) == null)
            .Select(v => EF.Property<DateTimeOffset>(v, AuditColumns.CreatedAt))
            .ToListAsync(cancellationToken);
        var drivers = await db.Set<Driver>().CountAsync(d => EF.Property<Guid?>(d, AuditColumns.CreatedBy) == null, cancellationToken);
        var licences = await db.Set<Driver>().CountAsync(
            d => EF.Property<Guid?>(d, AuditColumns.CreatedBy) == null && d.LicenceExpiresOn != null, cancellationToken);
        return seeded.Count >= DemoVehicles.For(organisation, businessDate.Today).Count
            && drivers >= DemoDrivers.For(organisation).Count
            && licences >= DemoDrivers.For(organisation).Count(d => d.LicenceExpiresInDays is not null)
            && time.GetUtcNow() - seeded.Max() <= VehicleSeedLifetime;
    }

    // Inside the organisation's tenant scope: its vehicles, records, readings, log entries, drivers and assignments (visitors' ones too, which the shared
    // test organisations do not keep) are deleted, through the tenant filter, and the demo set written.
    // Foreign keys are ON DELETE RESTRICT, so every table that refers to a vehicle is emptied here first: a new one is
    // added to this list, or the reseed fails and keeps the old data. The new vehicles' to-dos are made again by their
    // recalculation.
    private async Task ReplaceVehiclesAsync(string organisation, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var old = await db.Set<Vehicle>().CountAsync(cancellationToken);
        db.RemoveRange(await db.Set<VehicleAssignment>().ToListAsync(cancellationToken));
        db.RemoveRange(await db.Set<Todo>().ToListAsync(cancellationToken));
        db.RemoveRange(await db.Set<DueItem>().ToListAsync(cancellationToken));
        db.RemoveRange(await db.Set<OdometerReading>().ToListAsync(cancellationToken));
        var files = await db.Set<Attachment>().ToListAsync(cancellationToken);
        db.RemoveRange(files); // Before the entries, records and vehicles they belong to.
        db.RemoveRange(await db.Set<LogEntry>().ToListAsync(cancellationToken)); // Before the records they refer to.
        db.RemoveRange(await db.Set<ComplianceRecord>().ToListAsync(cancellationToken));
        await db.SaveChangesAsync(cancellationToken);
        db.RemoveRange(await db.Set<Vehicle>().ToListAsync(cancellationToken));
        db.RemoveRange(await db.Set<Driver>().ToListAsync(cancellationToken));
        await db.SaveChangesAsync(cancellationToken);

        var seeds = DemoVehicles.For(organisation, businessDate.Today);
        foreach (var seed in seeds)
        {
            db.Add(seed.Vehicle);
        }

        // Saved first, so each vehicle has its key for its records and readings.
        await db.SaveChangesAsync(cancellationToken);
        var now = time.GetUtcNow();
        foreach (var seed in seeds)
        {
            foreach (var r in seed.Records)
            {
                db.Add(new ComplianceRecord(seed.Vehicle.Id, r.Code, r.IssuedOn, r.ExpiryDate, r.EndOdometerKm, r.CertificateNumber, null));
            }

            // A month apart, the latest now.
            for (var i = 0; i < seed.ReadingsKm.Count; i++)
            {
                var recordedAt = now.AddDays(-30 * (seed.ReadingsKm.Count - 1 - i));
                db.Add(new OdometerReading(seed.Vehicle.Id, seed.ReadingsKm[i], recordedAt, OdometerSource.Manual));
            }
        }

        foreach (var entry in DemoLogEntries.For(organisation, businessDate.Today, seeds.ToDictionary(s => s.Vehicle.Plate, s => s.Vehicle.Id)))
        {
            db.Add(entry);
        }

        await AddDriversAsync(organisation, seeds.ToDictionary(s => s.Vehicle.Plate, s => s.Vehicle.Id), cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        db.ChangeTracker.Clear();
        foreach (var file in files)
        {
            fileStore.Delete(file.TenantId, file.Id); // After the commit, so a failed reseed keeps the files with their rows.
        }

        LogVehiclesSeeded(logger, seeds.Count, old);

        // Their due items now, rather than at the daily job's next run (each vehicle in its own transaction, as the
        // job does it).
        await recalculation.RecalculateOrganisationAsync(cancellationToken);
    }

    // The drivers and their assignments, in the same transaction; the caller saves the assignments.
    private async Task AddDriversAsync(string organisation, Dictionary<string, Guid> vehicleIds, CancellationToken cancellationToken)
    {
        var today = businessDate.Today;
        foreach (var seed in DemoDrivers.For(organisation))
        {
            var driver = new Driver(seed.Name);
            if (seed.UserEmail is not null)
            {
                // Null, so not linked, when the Super Admin has changed the shared account's email, or a visitor's own user has it.
                driver.LinkTo(await db.Set<AppUser>().Where(u => u.IsDemo && u.Email == seed.UserEmail).Select(u => (Guid?)u.Id).SingleOrDefaultAsync(cancellationToken));
            }

            if (seed.LicenceExpiresInDays is { } days)
            {
                driver.SetLicence(today.AddDays(days));
            }

            db.Add(driver);
            await db.SaveChangesAsync(cancellationToken); // Its key, for its assignments.
            foreach (var a in seed.Assignments)
            {
                var assignment = new VehicleAssignment(vehicleIds[a.Plate], driver.Id, today.AddDays(-a.StartedDaysAgo), today);
                if (a.EndedDaysAgo is { } ended)
                {
                    assignment.End(today.AddDays(-ended), today);
                }

                db.Add(assignment);
            }
        }
    }

    // Whether any organisation has a user with one of these emails, read in each organisation inside its own tenant
    // scope: the filter is never switched off, and the read gives only whether such a row exists. Organisations
    // are few.
    private async Task<bool> AnyOrganisationUserHasAsync(List<string> emails, CancellationToken cancellationToken)
    {
        var tenantIds = await db.Tenants.AsNoTracking().Select(t => t.Id).ToListAsync(cancellationToken);
        foreach (var tenantId in tenantIds)
        {
            using (TenantScope.For(tenantId))
            {
                if (await db.Set<AppUser>().AnyAsync(u => emails.Contains(u.Email), cancellationToken))
                {
                    return true;
                }
            }
        }

        return false;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Demo data: {Count} demo accounts and their organisations written")]
    private static partial void LogSeeded(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Information, Message = "Demo data: {Count} vehicles written for a demo organisation, replacing {Old}")]
    private static partial void LogVehiclesSeeded(ILogger logger, int count, int old);

    [LoggerMessage(Level = LogLevel.Information, Message = "Demo data: already there")]
    private static partial void LogAlreadySeeded(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Demo data not written: {Count} demo email(s) already belong to another user")]
    private static partial void LogEmailTaken(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "Demo data: no connection string; nothing written")]
    private static partial void LogNoConnectionString(ILogger logger);

    [LoggerMessage(Level = LogLevel.Error, Message = "Demo data not written; the next start tries again")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
