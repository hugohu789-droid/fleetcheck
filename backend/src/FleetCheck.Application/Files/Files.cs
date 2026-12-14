using FleetCheck.Application.Common;

namespace FleetCheck.Application.Files;

/// <summary>
/// A receipt or photo of a log entry or a compliance record (specs/maintenance-and-usage.md, "Vehicle log", task 3), or a
/// photo of a vehicle (specs/vehicles.md, "Vehicle photos").
/// </summary>
/// <param name="ContentType"><c>image/jpeg</c> or <c>image/png</c>.</param>
/// <param name="Size">In bytes.</param>
public sealed record FileResponse(Guid Id, string FileName, string ContentType, int Size);

/// <summary>A file as it arrived.</summary>
/// <param name="Size">Its length in bytes.</param>
public sealed record UploadedFile(string? FileName, long Size, Stream Content);

/// <summary>A kept file, opened for sending; the caller disposes <paramref name="Content"/>.</summary>
public sealed record OpenedFile(string FileName, string ContentType, Stream Content);

/// <summary>
/// The picture as it was sent, or the small one kept beside a vehicle's photo: a page of the list would otherwise load some
/// 20 MB. The page that sends the photo draws both, since the API has no picture library.
/// </summary>
public enum PictureSize
{
    Full,
    Small,
}

/// <summary>What a file is added to: exactly one of the three.</summary>
public sealed record FileOwner(Guid? LogEntryId, Guid? ComplianceRecordId, Guid? VehicleId)
{
    public static FileOwner Entry(Guid id) => new(id, null, null);

    public static FileOwner Record(Guid id) => new(null, id, null);

    public static FileOwner Vehicle(Guid id) => new(null, null, id);
}

/// <summary>No place to keep files is set (<c>Files:Path</c>), as on the live site: the file endpoints do not exist there.</summary>
public sealed class FilesDisabledException() : Exception("Files are switched off here.");

/// <summary>
/// Where the pictures are kept. A folder today; cloud storage can take its place without touching the feature. A file is
/// found by its organisation and its own ID, never by a name from a request.
/// </summary>
public interface IFileStore
{
    /// <summary>Whether a place is set. When not, nothing is saved or opened.</summary>
    bool IsEnabled { get; }

    Task SaveAsync(Guid tenantId, Guid fileId, PictureSize size, ReadOnlyMemory<byte> content, CancellationToken cancellationToken);

    /// <returns>Null when there is no such file.</returns>
    Stream? Open(Guid tenantId, Guid fileId, PictureSize size);

    /// <summary>Deletes the file, and the small picture, if they are there. A failure is logged, not thrown: the row decides what exists.</summary>
    void Delete(Guid tenantId, Guid fileId);
}

/// <summary>
/// The files of the entries, records and vehicles the caller may see, through the tenant filter: another organisation's is the same
/// 404 as a made-up ID (SPEC 7.1 rule 7). Implemented in Infrastructure.
/// </summary>
public interface IFiles
{
    /// <exception cref="NotFoundException">No such entry, record or vehicle the caller may see.</exception>
    /// <exception cref="ForbiddenException">The caller may not change the entry, add records to the vehicle, or edit the vehicle.</exception>
    /// <param name="thumbnail">The small picture; for a vehicle's photo only, which needs one.</param>
    /// <exception cref="FieldInvalidException">
    /// On <c>file</c>: not a picture, too large, one too many, or the vehicle is archived. On <c>thumbnail</c>: missing,
    /// not a picture, or too large.
    /// </exception>
    Task<FileResponse> AddAsync(FileOwner owner, UploadedFile file, UploadedFile? thumbnail, CancellationToken cancellationToken);

    /// <exception cref="NotFoundException">No such file the caller may see, or it is missing in the store.</exception>
    /// <param name="size">The small one of a file that has none is the picture itself.</param>
    Task<OpenedFile> OpenAsync(Guid id, PictureSize size, CancellationToken cancellationToken);

    /// <exception cref="NotFoundException">No such file the caller may see.</exception>
    /// <exception cref="ForbiddenException">As for adding one.</exception>
    Task RemoveAsync(Guid id, CancellationToken cancellationToken);
}

/// <summary>Use case for adding a file to a log entry, a compliance record or a vehicle.</summary>
public sealed class AddFile(IFiles files, ICurrentUser user)
{
    /// <param name="file">Null when the request had none.</param>
    public Task<FileResponse> ExecuteAsync(FileOwner owner, UploadedFile? file, UploadedFile? thumbnail, CancellationToken cancellationToken)
    {
        user.EnsureOrganisationUser();
        return files.AddAsync(owner, file ?? throw new FieldInvalidException("File", "Choose a photo."), thumbnail, cancellationToken);
    }
}

/// <summary>Use case for <c>GET /api/files/{id}</c>.</summary>
public sealed class OpenFile(IFiles files, ICurrentUser user)
{
    /// <param name="size"><c>small</c>, or null for the picture as it was sent.</param>
    /// <exception cref="FieldInvalidException">On <c>size</c>: anything else.</exception>
    public Task<OpenedFile> ExecuteAsync(Guid id, string? size, CancellationToken cancellationToken)
    {
        user.EnsureOrganisationUser();
        var wanted = size switch
        {
            null => PictureSize.Full,
            "small" => PictureSize.Small,
            _ => throw new FieldInvalidException("Size", "The size is small, or left out."),
        };
        return files.OpenAsync(id, wanted, cancellationToken);
    }
}

/// <summary>Use case for <c>POST /api/files/{id}/remove</c>.</summary>
public sealed class RemoveFile(IFiles files, ICurrentUser user)
{
    public Task ExecuteAsync(Guid id, CancellationToken cancellationToken)
    {
        user.EnsureOrganisationUser();
        return files.RemoveAsync(id, cancellationToken);
    }
}
