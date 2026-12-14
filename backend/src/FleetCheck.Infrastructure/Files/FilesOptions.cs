using Microsoft.Extensions.Options;

namespace FleetCheck.Infrastructure.Files;

/// <summary>
/// Where receipts and photos are kept, section <c>Files</c> (specs/maintenance-and-usage.md, "Vehicle log", task 3):
/// <c>Files__Path</c> in compose.yaml. Not set, as on the live site, files are off; a public demo clears it (Program.cs).
/// </summary>
public sealed class FilesOptions
{
    public const string Section = "Files";

    public string? Path { get; set; }

    /// <summary>
    /// Stops the API at start-up when the folder is set but cannot be written to; otherwise the pages would offer the
    /// button and every upload would fail.
    /// </summary>
    public sealed class Validator : IValidateOptions<FilesOptions>
    {
        public ValidateOptionsResult Validate(string? name, FilesOptions options)
        {
            if (string.IsNullOrWhiteSpace(options.Path))
            {
                return ValidateOptionsResult.Success;
            }

            try
            {
                Directory.CreateDirectory(options.Path);
                var probe = System.IO.Path.Combine(options.Path, $".write-test-{Guid.NewGuid():N}");
                File.WriteAllBytes(probe, []);
                File.Delete(probe);
                return ValidateOptionsResult.Success;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                return ValidateOptionsResult.Fail($"Files:Path (environment variable Files__Path) is not a folder the API can write to: {exception.Message}");
            }
        }
    }
}
