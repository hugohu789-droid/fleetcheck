using FleetCheck.Domain.Common;

namespace FleetCheck.Domain.Attachments;

/// <summary>The kinds of picture that can be kept. A PDF is not one of them (Hugo, 2026-12-13).</summary>
public enum PictureType
{
    Jpeg,
    Png,
}

public enum AttachmentStatus
{
    Active,

    /// <summary>Listed nowhere and not opened; the row is kept (docs/database.md, no physical delete).</summary>
    Removed,
}

/// <summary>
/// A receipt or photo of one log entry or one compliance record (specs/maintenance-and-usage.md, "Vehicle log", task 3),
/// or a photo of a vehicle (specs/vehicles.md, "Vehicle photos"), which also has a small picture for the lists.
/// The picture itself is in the file store, under this row's ID.
/// </summary>
public sealed class Attachment : Entity, ITenantOwned
{
    /// <summary>The most one entry, record or vehicle has at a time.</summary>
    public const int MaxPerOwner = 5;

    public const int FileNameMaxLength = 100;

    /// <summary>The most bytes the small picture of a vehicle's photo has, so a page of the list stays light.</summary>
    public const int ThumbnailMaxSize = 200 * 1024;

    private static readonly byte[] _jpegStart = [0xFF, 0xD8, 0xFF];
    private static readonly byte[] _pngStart = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <param name="fileName">The name it had on the user's device; kept only to show, and cleaned.</param>
    /// <exception cref="ArgumentException">It does not belong to exactly one of the three, or the size is not positive.</exception>
    public Attachment(Guid? logEntryId, Guid? complianceRecordId, Guid? vehicleId, string? fileName, PictureType type, int size)
    {
        if (new[] { logEntryId, complianceRecordId, vehicleId }.Count(id => id is not null) != 1)
        {
            throw new ArgumentException("A file belongs to a log entry, a compliance record or a vehicle.", nameof(logEntryId));
        }

        LogEntryId = logEntryId;
        ComplianceRecordId = complianceRecordId;
        VehicleId = vehicleId;
        FileName = CleanName(fileName, type);
        Type = type;
        Size = size > 0 ? size : throw new ArgumentOutOfRangeException(nameof(size));
    }

    // For EF Core, which sets the stored values.
    private Attachment()
    {
        FileName = string.Empty;
    }

    public Guid TenantId { get; private set; }

    public Guid? LogEntryId { get; private set; }

    public Guid? ComplianceRecordId { get; private set; }

    /// <summary>Set for a photo of the vehicle itself, not for one of its entries or records.</summary>
    public Guid? VehicleId { get; private set; }

    public string FileName { get; private set; }

    public PictureType Type { get; private set; }

    /// <summary>In bytes.</summary>
    public int Size { get; private set; }

    public AttachmentStatus Status { get; private set; }

    public void Remove() => Status = AttachmentStatus.Removed;

    /// <summary>What a file is by its first bytes, whatever its name says; null for anything that is not allowed.</summary>
    public static PictureType? TypeOf(ReadOnlySpan<byte> content)
    {
        if (content.StartsWith(_jpegStart))
        {
            return PictureType.Jpeg;
        }

        return content.StartsWith(_pngStart) ? PictureType.Png : null;
    }

    // The last part of a path, with no control characters, and ending as its type does, so a downloaded file opens.
    private static string CleanName(string? fileName, PictureType type)
    {
        var name = (fileName ?? string.Empty).Split('/', '\\')[^1];
        name = new string(name.Where(c => !char.IsControl(c)).ToArray()).Trim();
        string[] endings = type == PictureType.Jpeg ? [".jpg", ".jpeg"] : [".png"];
        var ending = endings.FirstOrDefault(e => name.EndsWith(e, StringComparison.OrdinalIgnoreCase));
        var stem = ending is null ? name : name[..^ending.Length];
        ending ??= endings[0];
        if (stem.Length == 0)
        {
            stem = "photo";
        }

        var length = Math.Min(stem.Length, FileNameMaxLength - ending.Length);
        if (length < stem.Length && char.IsHighSurrogate(stem[length - 1]))
        {
            length--; // Not through the middle of an emoji: half of one is not text the database takes.
        }

        return stem[..length] + ending;
    }
}
