using System.Net.Http.Headers;

namespace FleetCheck.Integration.Tests.Files;

/// <summary>Pictures to upload, and a folder of its own for each test to keep them in.</summary>
internal sealed class FileTestData : IDisposable
{
    public static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3, 4, 5, 6];
    public static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 7, 8, 9];

    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("fleetcheck-files-");

    public string Root => _folder.FullName;

    /// <summary>The settings that switch files on.</summary>
    public Dictionary<string, string> Settings => new() { ["Files:Path"] = Root };

    /// <summary>The files kept now, as paths below the folder, with forward slashes.</summary>
    public IReadOnlyList<string> Kept =>
        [.. _folder.GetFiles("*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(Root, f.FullName).Replace('\\', '/')).Order(StringComparer.Ordinal)];

    public static MultipartFormDataContent Form(byte[] content, string fileName = "receipt.jpg", string contentType = "image/jpeg")
    {
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        return new MultipartFormDataContent { { file, "file", fileName } };
    }

    /// <summary>A vehicle's photo with its small picture; none of it in the form when <paramref name="small"/> is null.</summary>
    public static MultipartFormDataContent PhotoForm(byte[] content, byte[]? small, string fileName = "truck.jpg")
    {
        var form = Form(content, fileName);
        if (small is not null)
        {
            form.Add(new ByteArrayContent(small), "thumbnail", "small.jpg");
        }

        return form;
    }

    /// <summary>A JPEG of so many bytes.</summary>
    public static byte[] JpegOf(int size)
    {
        var content = new byte[size];
        Jpeg.CopyTo(content, 0);
        return content;
    }

    public void Dispose() => _folder.Delete(recursive: true);
}
