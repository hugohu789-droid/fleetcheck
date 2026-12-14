using FleetCheck.Application.Files;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FleetCheck.Infrastructure.Files;

/// <summary>
/// Keeps the files in a folder on the API's own disk, <see cref="FilesOptions.Path"/>: one folder for each organisation, and in it each
/// file under its ID, the small picture beside it. With no path, files are off (specs/maintenance-and-usage.md, "Vehicle log", task 3).
/// </summary>
internal sealed partial class FolderFileStore(IOptions<FilesOptions> options, ILogger<FolderFileStore> logger) : IFileStore
{
    private readonly string? _root = string.IsNullOrWhiteSpace(options.Value.Path) ? null : Path.GetFullPath(options.Value.Path);

    public bool IsEnabled => _root is not null;

    public async Task SaveAsync(Guid tenantId, Guid fileId, PictureSize size, ReadOnlyMemory<byte> content, CancellationToken cancellationToken)
    {
        var path = PathOf(tenantId, fileId, size);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!); // Has one: PathOf puts the file in a folder.
        await using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
        await stream.WriteAsync(content, cancellationToken);
    }

    public Stream? Open(Guid tenantId, Guid fileId, PictureSize size)
    {
        try
        {
            return new FileStream(PathOf(tenantId, fileId, size), FileMode.Open, FileAccess.Read, FileShare.Read);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    public void Delete(Guid tenantId, Guid fileId)
    {
        if (!IsEnabled)
        {
            return;
        }

        foreach (var size in Enum.GetValues<PictureSize>())
        {
            try
            {
                var path = PathOf(tenantId, fileId, size);
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                LogNotDeleted(logger, exception, fileId);
            }
        }
    }

    // Two IDs and one of two endings, so no name from a request can lead outside the folder.
    private string PathOf(Guid tenantId, Guid fileId, PictureSize size) =>
        Path.Combine(_root ?? throw new FilesDisabledException(), tenantId.ToString("D"), fileId.ToString("D") + (size == PictureSize.Small ? "-small" : ""));

    [LoggerMessage(Level = LogLevel.Warning, Message = "File {FileId} could not be deleted from the store")]
    private static partial void LogNotDeleted(ILogger logger, Exception exception, Guid fileId);
}
