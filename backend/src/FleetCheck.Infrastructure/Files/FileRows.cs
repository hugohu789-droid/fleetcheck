using FleetCheck.Application.Authorization;
using FleetCheck.Application.Common;
using FleetCheck.Application.Files;
using FleetCheck.Domain.Attachments;
using FleetCheck.Domain.Vehicles;
using FleetCheck.Infrastructure.Persistence;
using FleetCheck.Infrastructure.Vehicles;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FleetCheck.Infrastructure.Files;

/// <summary>
/// The <c>attachment</c> rows and the files they stand for. An entry, a record, a vehicle and a file are loaded through the tenant
/// filter and <see cref="VisibleVehicles"/>: whoever sees the entry, record or vehicle sees its files, and nobody else.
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
    private const string _thumbnailField = "Thumbnail";
    private const string _notAPicture = "Only JPEG and PNG pictures can be added.";
    private const long _bytesPerMb = 1024 * 1024;

    private Guid TenantId => currentTenant.TenantId ?? throw new TenantContextMissingException();

    public async Task<FileResponse> AddAsync(FileOwner owner, UploadedFile file, UploadedFile? thumbnail, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var vehicleStatus = await LockAndAuthoriseAsync(owner, cancellationToken);
        if (owner.VehicleId is not null && vehicleStatus == OperationalStatus.Archived)
        {
            throw new FieldInvalidException(_field, "An archived vehicle gets no new photos.");
        }

        var count = await visible.Attachments
            .CountAsync(
                a => a.LogEntryId == owner.LogEntryId && a.ComplianceRecordId == owner.ComplianceRecordId && a.VehicleId == owner.VehicleId, cancellationToken);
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

        var content = await ReadAsync(file, cancellationToken); // At most 10 MB: checked above.
        var type = Attachment.TypeOf(content) ?? throw new FieldInvalidException(_field, _notAPicture);
        var small = owner.VehicleId is null ? null : await ReadThumbnailAsync(thumbnail, cancellationToken);

        var attachment = new Attachment(owner.LogEntryId, owner.ComplianceRecordId, owner.VehicleId, file.FileName, type, content.Length);
        db.Add(attachment); // Gives it its key, which is the file's name in the store.
        try
        {
            // The files first: a row is never there without them.
            await store.SaveAsync(tenantId, attachment.Id, PictureSize.Full, content, cancellationToken);
            if (small is not null)
            {
                await store.SaveAsync(tenantId, attachment.Id, PictureSize.Small, small, cancellationToken);
            }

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

    public async Task<OpenedFile> OpenAsync(Guid id, PictureSize size, CancellationToken cancellationToken)
    {
        var attachment = await visible.Attachments.AsNoTracking().SingleOrDefaultAsync(a => a.Id == id, cancellationToken)
            ?? throw new NotFoundException("File", id);

        // Only a vehicle's photo has a small one, and it can be of the other type than the photo: told by its first bytes.
        if (size == PictureSize.Small && attachment.VehicleId is not null && store.Open(TenantId, id, PictureSize.Small) is { } small)
        {
            return new OpenedFile(attachment.FileName, (await TypeOfAsync(small, cancellationToken)).ContentType(), small);
        }

        var content = store.Open(TenantId, id, PictureSize.Full);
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
            .Select(a => new FileOwner(a.LogEntryId, a.ComplianceRecordId, a.VehicleId))
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("File", id);
        await LockAndAuthoriseAsync(owner, cancellationToken);

        // Read again under the lock: someone else may have removed it while this waited.
        var attachment = await visible.Attachments.SingleOrDefaultAsync(a => a.Id == id, cancellationToken) ?? throw new NotFoundException("File", id);
        attachment.Remove();
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static async Task<byte[]> ReadAsync(UploadedFile file, CancellationToken cancellationToken)
    {
        var content = new byte[file.Size];
        await file.Content.ReadExactlyAsync(content, cancellationToken);
        return content;
    }

    private static async Task<byte[]> ReadThumbnailAsync(UploadedFile? thumbnail, CancellationToken cancellationToken)
    {
        if (thumbnail is null)
        {
            throw new FieldInvalidException(_thumbnailField, "A vehicle's photo needs its small picture.");
        }

        if (thumbnail.Size > Attachment.ThumbnailMaxSize)
        {
            throw new FieldInvalidException(_thumbnailField, $"The small picture has at most {Attachment.ThumbnailMaxSize / 1024} KB.");
        }

        var content = await ReadAsync(thumbnail, cancellationToken);
        return Attachment.TypeOf(content) is null ? throw new FieldInvalidException(_thumbnailField, _notAPicture) : content;
    }

    // Was checked when it was added, so it is one of the two; the stream is left at its start.
    private static async Task<PictureType> TypeOfAsync(Stream content, CancellationToken cancellationToken)
    {
        var start = new byte[8];
        await content.ReadAtLeastAsync(start, start.Length, throwOnEndOfStream: false, cancellationToken);
        content.Position = 0;
        return Attachment.TypeOf(start) ?? PictureType.Jpeg;
    }

    // For an entry, who may change it; for a record, who may add one to the vehicle; for a vehicle, who may edit it.
    // Returns the vehicle's status, which cannot change before the transaction ends.
    private async Task<OperationalStatus> LockAndAuthoriseAsync(FileOwner owner, CancellationToken cancellationToken)
    {
        if (owner.VehicleId is { } vehicleId)
        {
            var status = await visible.LockAsync(vehicleId, cancellationToken);
            return currentUser.Holds(Permissions.VehicleWrite) ? status : throw new ForbiddenException("Your roles do not let you edit vehicles.");
        }

        if (owner.LogEntryId is { } entryId)
        {
            var ofEntry = await visible.LogEntries.Where(e => e.Id == entryId).Select(e => (Guid?)e.VehicleId).SingleOrDefaultAsync(cancellationToken)
                ?? throw new NotFoundException("Log entry", entryId);
            var status = await visible.LockAsync(ofEntry, cancellationToken);
            var entry = await visible.LogEntries.SingleOrDefaultAsync(e => e.Id == entryId, cancellationToken)
                ?? throw new NotFoundException("Log entry", entryId);
            await visible.EnsureMayChangeAsync(entry, time.GetUtcNow(), cancellationToken);
            return status;
        }

        var recordId = owner.ComplianceRecordId!.Value; // One of the three is set.
        var ofRecord = await visible.Records.Where(r => r.Id == recordId).Select(r => (Guid?)r.VehicleId).SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Compliance record", recordId);
        if (!currentUser.Holds(Permissions.VehicleRecordWrite))
        {
            throw new ForbiddenException("Your roles do not let you add to records.");
        }

        var ofVehicle = await visible.LockAsync(ofRecord, cancellationToken);
        await visible.EnsureMayHandleAsync(ofRecord, cancellationToken);
        return ofVehicle;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "File {FileId} has a row but is missing in the store")]
    private static partial void LogMissing(ILogger logger, Guid fileId);
}

internal static class AttachmentMapping
{
    public static FileResponse ToResponse(this Attachment a) => new(a.Id, a.FileName, a.Type.ContentType(), a.Size);

    public static string ContentType(this PictureType type) => type == PictureType.Png ? "image/png" : "image/jpeg";
}
