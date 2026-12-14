using FleetCheck.Domain.Attachments;

namespace FleetCheck.Domain.Tests.Attachments;

/// <summary>specs/maintenance-and-usage.md, "Vehicle log", task 3: what a kept picture is and how it is named.</summary>
public class AttachmentTests
{
    [Theory]
    [InlineData("receipt.jpg", PictureType.Jpeg, "receipt.jpg")]
    [InlineData("IMG 1.JPEG", PictureType.Jpeg, "IMG 1.jpeg")]
    [InlineData("scan.png", PictureType.Png, "scan.png")]
    [InlineData("scan.png", PictureType.Jpeg, "scan.png.jpg")] // Ends as its bytes say, not its name.
    [InlineData("../../x", PictureType.Jpeg, "x.jpg")]
    [InlineData("C:\\photos\\van.png", PictureType.Png, "van.png")]
    [InlineData("a\r\nb\0.jpg", PictureType.Jpeg, "ab.jpg")]
    [InlineData(".jpg", PictureType.Jpeg, "photo.jpg")]
    [InlineData("  ", PictureType.Png, "photo.png")]
    [InlineData(null, PictureType.Png, "photo.png")]
    public void TheNameIsTheLastPartAndEndsAsTheType(string? given, PictureType type, string kept) =>
        Assert.Equal(kept, new Attachment(Guid.NewGuid(), null, null, given, type, 10).FileName);

    [Fact]
    public void ALongNameIsCutAndKeepsItsEnding()
    {
        var name = new Attachment(null, Guid.NewGuid(), null, new string('a', 300) + ".jpeg", PictureType.Jpeg, 10).FileName;

        Assert.Equal(new string('a', Attachment.FileNameMaxLength - 5) + ".jpeg", name);
    }

    [Fact]
    public void ALongNameIsNotCutThroughAnEmoji()
    {
        var kept = new string('a', Attachment.FileNameMaxLength - 5); // With ".jpg", one short of the limit.

        Assert.Equal(kept + ".jpg", new Attachment(null, Guid.NewGuid(), null, kept + "\U0001F69A.jpg", PictureType.Jpeg, 10).FileName);
    }

    [Theory]
    [InlineData("FFD8FFE000104A464946", PictureType.Jpeg)]
    [InlineData("89504E470D0A1A0A0000", PictureType.Png)]
    [InlineData("255044462D312E37", null)] // %PDF-1.7
    [InlineData("4D5A90000300", null)] // A Windows program.
    [InlineData("89504E47", null)] // Only the start of a PNG's first bytes.
    [InlineData("", null)]
    public void TheTypeIsWhatTheFirstBytesSay(string bytes, PictureType? type) =>
        Assert.Equal(type, Attachment.TypeOf(Convert.FromHexString(bytes)));

    [Fact]
    public void ItBelongsToExactlyOneEntryRecordOrVehicle()
    {
        Assert.Throws<ArgumentException>(() => new Attachment(null, null, null, "a.jpg", PictureType.Jpeg, 10));
        Assert.Throws<ArgumentException>(() => new Attachment(Guid.NewGuid(), Guid.NewGuid(), null, "a.jpg", PictureType.Jpeg, 10));
        Assert.Throws<ArgumentException>(() => new Attachment(null, Guid.NewGuid(), Guid.NewGuid(), "a.jpg", PictureType.Jpeg, 10));
        Assert.NotNull(new Attachment(null, null, Guid.NewGuid(), "a.jpg", PictureType.Jpeg, 10).VehicleId);
        Assert.Throws<ArgumentOutOfRangeException>(() => new Attachment(Guid.NewGuid(), null, null, "a.jpg", PictureType.Jpeg, 0));
    }
}
