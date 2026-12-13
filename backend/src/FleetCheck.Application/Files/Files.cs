using FleetCheck.Application.Common;

namespace FleetCheck.Application.Files;

/// <summary>A receipt or photo of a log entry or a compliance record (specs/maintenance-and-usage.md, "Vehicle log", task 3).</summary>
/// <param name="ContentType"><c>image/jpeg</c> or <c>image/png</c>.</param>
/// <param name="Size">In bytes.</param>
public sealed record FileResponse(Guid Id, string FileName, string ContentType, int Size);

/// <summary>A file as it arrived.</summary>
/// <param name="Size">Its length in bytes.</param>
public sealed record UploadedFile(string? FileName, long Size, Stream Content);

/// <summary>A kept file, opened for sending; the caller disposes <paramref name="Content"/>.</summary>
public sealed record OpenedFile(string FileName, string ContentType, Stream Content);

/// <summary>What a file is added to: exactly one of the two.</summary>
public sealed record FileOwner(Guid? LogEntryId, Guid? ComplianceRecordId)
{
    public static FileOwner Entry(Guid id) => new(id, null);

    public static FileOwner Record(Guid id) => new(null, id);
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

    Task SaveAsync(Guid tenantId, Guid fileId, ReadOnlyMemory<byte> content, CancellationToken cancellationToken);

    /// <returns>Null when there is no such file.</returns>
    Stream? Open(Guid tenantId, Guid fileId);

    /// <summary>Deletes the file if it is there. A failure is logged, not thrown: the row decides what exists.</summary>
    void Delete(Guid tenantId, Guid fileId);
}

/// <summary>
/// The files of the entries and records the caller may see, through the tenant filter: another organisation's is the same
/// 404 as a made-up ID (SPEC 7.1 rule 7). Implemented in Infrastructure.
/// </summary>
public interface IFiles
{
    /// <exception cref="NotFoundException">No such entry or record the caller may see.</exception>
    /// <exception cref="ForbiddenException">The caller may not change the entry, or add records to the vehicle.</exception>
    /// <exception cref="FieldInvalidException">On <c>file</c>: not a picture, too large, or one too many.</exception>
    Task<FileResponse> AddAsync(FileOwner owner, UploadedFile file, CancellationToken cancellationToken);

    /// <exception cref="NotFoundException">No such file the caller may see, or it is missing in the store.</exception>
    Task<OpenedFile> OpenAsync(Guid id, CancellationToken cancellationToken);

    /// <exception cref="NotFoundException">No such file the caller may see.</exception>
    /// <exception cref="ForbiddenException">As for adding one.</exception>
    Task RemoveAsync(Guid id, CancellationToken cancellationToken);
}

/// <summary>Use case for <c>POST /api/log-entries/{id}/files</c> and <c>POST /api/compliance-records/{id}/files</c>.</summary>
public sealed class AddFile(IFiles files, ICurrentUser user)
{
    /// <param name="file">Null when the request had none.</param>
    public Task<FileResponse> ExecuteAsync(FileOwner owner, UploadedFile? file, CancellationToken cancellationToken)
    {
        user.EnsureOrganisationUser();
        return files.AddAsync(owner, file ?? throw new FieldInvalidException("File", "Choose a photo."), cancellationToken);
    }
}

/// <summary>Use case for <c>GET /api/files/{id}</c>.</summary>
public sealed class OpenFile(IFiles files, ICurrentUser user)
{
    public Task<OpenedFile> ExecuteAsync(Guid id, CancellationToken cancellationToken)
    {
        user.EnsureOrganisationUser();
        return files.OpenAsync(id, cancellationToken);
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
