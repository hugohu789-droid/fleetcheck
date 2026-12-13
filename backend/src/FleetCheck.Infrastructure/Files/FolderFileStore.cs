using FleetCheck.Application.Files;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace FleetCheck.Infrastructure.Files;

/// <summary>
/// Keeps the files in a folder on the API's own disk, <c>Files:Path</c>: one folder for each organisation, and in it each
/// file under its ID. With no path, files are off (specs/maintenance-and-usage.md, "Vehicle log", task 3).
/// </summary>
internal sealed partial class FolderFileStore(IConfiguration configuration, ILogger<FolderFileStore> logger) : IFileStore
{
    private readonly string? _root = configuration["Files:Path"] is { } path && !string.IsNullOrWhiteSpace(path) ? Path.GetFullPath(path) : null;

    public bool IsEnabled => _root is not null;

    public async Task SaveAsync(Guid tenantId, Guid fileId, ReadOnlyMemory<byte> content, CancellationToken cancellationToken)
    {
        var path = PathOf(tenantId, fileId);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!); // Has one: PathOf puts the file in a folder.
        await using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
        await stream.WriteAsync(content, cancellationToken);
    }

    public Stream? Open(Guid tenantId, Guid fileId)
    {
        try
        {
            return new FileStream(PathOf(tenantId, fileId), FileMode.Open, FileAccess.Read, FileShare.Read);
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

        try
        {
            var path = PathOf(tenantId, fileId);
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

    // Two IDs and nothing else, so no name from a request can lead outside the folder.
    private string PathOf(Guid tenantId, Guid fileId) =>
        Path.Combine(_root ?? throw new FilesDisabledException(), tenantId.ToString("D"), fileId.ToString("D"));

    [LoggerMessage(Level = LogLevel.Warning, Message = "File {FileId} could not be deleted from the store")]
    private static partial void LogNotDeleted(ILogger logger, Exception exception, Guid fileId);
}
