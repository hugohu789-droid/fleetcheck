using FleetCheck.Application.Authorization;
using FleetCheck.Application.Common;
using FleetCheck.Application.Files;
using FleetCheck.Domain.Attachments;
using FleetCheck.Infrastructure.Persistence;
using FleetCheck.Infrastructure.Vehicles;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FleetCheck.Infrastructure.Files;

/// <summary>
/// The <c>attachment</c> rows and the files they stand for. An entry, a record and a file are loaded through the tenant
/// filter and <see cref="VisibleVehicles"/>: whoever sees the entry or record sees its files, and nobody else.
/// </summary>
/// <remarks>
/// Each write takes the vehicle's row lock first, as the writes of entries and records do, so two uploads at once cannot
/// both be the fifth, and an assignment that ended meanwhile no longer counts.
/// </remarks>
internal sealed partial class FileRows(
    FleetCheckDbContext db,
    VisibleVehicles visible,
    IFileStore store,
    ICurrentUser currentUser,
    ICurrentTenant currentTenant,
    TimeProvider time,
    ILogger<FileRows> logger) : IFiles
{
    private const string _field = "File";
    private const long _bytesPerMb = 1024 * 1024;

    private Guid TenantId => currentTenant.TenantId ?? throw new TenantContextMissingException();

    public async Task<FileResponse> AddAsync(FileOwner owner, UploadedFile file, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await LockAndAuthoriseAsync(owner, cancellationToken);
        var count = await visible.Attachments
            .CountAsync(a => a.LogEntryId == owner.LogEntryId && a.ComplianceRecordId == owner.ComplianceRecordId, cancellationToken);
        if (count >= Attachment.MaxPerOwner)
        {
            throw new FieldInvalidException(_field, $"There are {Attachment.MaxPerOwner} photos already; remove one first.");
        }

        // Read on each upload, so a changed limit counts at once. The tenant table is not tenant-owned; the row read is
        // the current tenant's own (SPEC 7.1 rule 1).
        var tenantId = TenantId;
        var limit = await db.Tenants.Where(t => t.Id == tenantId).Select(t => t.MaxFileSizeMb).SingleAsync(cancellationToken);
        if (file.Size > limit * _bytesPerMb)
        {
            throw new FieldInvalidException(_field, $"A photo has at most {limit} MB in your organisation.");
        }

        var content = new byte[file.Size]; // At most 10 MB: checked above.
        await file.Content.ReadExactlyAsync(content, cancellationToken);
        var type = Attachment.TypeOf(content) ?? throw new FieldInvalidException(_field, "Only JPEG and PNG pictures can be added.");

        var attachment = new Attachment(owner.LogEntryId, owner.ComplianceRecordId, file.FileName, type, content.Length);
        db.Add(attachment); // Gives it its key, which is the file's name in the store.
        try
        {
            // The file first: a row is never there without its file.
            await store.SaveAsync(tenantId, attachment.Id, content, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            store.Delete(tenantId, attachment.Id);
            throw;
        }

        // Outside the try: when the connection breaks here, the row may be there or not. A file without a row is
        // only wasted space; a row without its file is a lost photo.
        await transaction.CommitAsync(cancellationToken);

        return attachment.ToResponse();
    }

    public async Task<OpenedFile> OpenAsync(Guid id, CancellationToken cancellationToken)
    {
        var attachment = await visible.Attachments.AsNoTracking().SingleOrDefaultAsync(a => a.Id == id, cancellationToken)
            ?? throw new NotFoundException("File", id);
        var content = store.Open(TenantId, id);
        if (content is null)
        {
            LogMissing(logger, id);
            throw new NotFoundException("File", id);
        }

        return new OpenedFile(attachment.FileName, attachment.Type.ContentType(), content);
    }

    /// <remarks>The file stays in the store, as the row does in its table; only the demo reseed deletes both.</remarks>
    public async Task RemoveAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var owner = await visible.Attachments
            .Where(a => a.Id == id)
            .Select(a => new FileOwner(a.LogEntryId, a.ComplianceRecordId))
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("File", id);
        await LockAndAuthoriseAsync(owner, cancellationToken);

        // Read again under the lock: someone else may have removed it while this waited.
        var attachment = await visible.Attachments.SingleOrDefaultAsync(a => a.Id == id, cancellationToken) ?? throw new NotFoundException("File", id);
        attachment.Remove();
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    // For an entry, who may change it; for a record, who may add one to the vehicle.
    private async Task LockAndAuthoriseAsync(FileOwner owner, CancellationToken cancellationToken)
    {
        if (owner.LogEntryId is { } entryId)
        {
            var ofEntry = await visible.LogEntries.Where(e => e.Id == entryId).Select(e => (Guid?)e.VehicleId).SingleOrDefaultAsync(cancellationToken)
                ?? throw new NotFoundException("Log entry", entryId);
            await visible.LockAsync(ofEntry, cancellationToken);
            var entry = await visible.LogEntries.SingleOrDefaultAsync(e => e.Id == entryId, cancellationToken)
                ?? throw new NotFoundException("Log entry", entryId);
            await visible.EnsureMayChangeAsync(entry, time.GetUtcNow(), cancellationToken);
            return;
        }

        var recordId = owner.ComplianceRecordId!.Value; // One of the two is set.
        var ofRecord = await visible.Records.Where(r => r.Id == recordId).Select(r => (Guid?)r.VehicleId).SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Compliance record", recordId);
        if (!currentUser.Holds(Permissions.VehicleRecordWrite))
        {
            throw new ForbiddenException("Your roles do not let you add to records.");
        }

        await visible.LockAsync(ofRecord, cancellationToken);
        await visible.EnsureMayHandleAsync(ofRecord, cancellationToken);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "File {FileId} has a row but is missing in the store")]
    private static partial void LogMissing(ILogger logger, Guid fileId);
}

internal static class AttachmentMapping
{
    public static FileResponse ToResponse(this Attachment a) => new(a.Id, a.FileName, a.Type.ContentType(), a.Size);

    public static string ContentType(this PictureType type) => type == PictureType.Png ? "image/png" : "image/jpeg";
}
