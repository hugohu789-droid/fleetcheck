using FleetCheck.Application.Authorization;
using FleetCheck.Application.Files;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FleetCheck.Api.Controllers;

/// <summary>
/// Receipts and photos of log entries and compliance records (specs/maintenance-and-usage.md, "Vehicle log", task 3), and
/// photos of vehicles (specs/vehicles.md, "Vehicle photos").
/// Only where a place to keep them is set (<see cref="FilesEnabledFilter"/>); elsewhere each endpoint is 404.
/// </summary>
/// <remarks>
/// What an entry's file needs beyond <c>vehicle:read</c> depends on the entry, and a file's on what it belongs to, so the
/// use case checks that: adding and removing, as changing the entry, adding a record or editing the vehicle; opening, as seeing it.
/// </remarks>
[ApiController]
[Route("api")]
[Produces("application/json")]
[ServiceFilter<FilesEnabledFilter>]
public sealed class FilesController(AddFile addFile, OpenFile openFile, RemoveFile removeFile) : ControllerBase
{
    // 10 MB, the largest limit an organisation can have, and the form around it; Nginx allows the same for these paths.
    private const int _maxRequestSize = 11 * 1024 * 1024;

    /// <summary>Add one picture (JPEG or PNG) to a log entry, at most 5 and each within the organisation's size limit; 400 on <c>file</c> otherwise.</summary>
    [Authorize(Policy = Permissions.VehicleRead)]
    [HttpPost("log-entries/{id:guid}/files")]
    [RequestSizeLimit(_maxRequestSize)]
    [ProducesResponseType<FileResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public Task<ActionResult<FileResponse>> AddToEntry(Guid id, IFormFile? file, CancellationToken cancellationToken) =>
        AddAsync(FileOwner.Entry(id), file, null, cancellationToken);

    /// <summary>Add one picture to a compliance record, by the same rules. Everyone who sees the vehicle can open it.</summary>
    [Authorize(Policy = Permissions.VehicleRecordWrite)]
    [HttpPost("compliance-records/{id:guid}/files")]
    [RequestSizeLimit(_maxRequestSize)]
    [ProducesResponseType<FileResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public Task<ActionResult<FileResponse>> AddToRecord(Guid id, IFormFile? file, CancellationToken cancellationToken) =>
        AddAsync(FileOwner.Record(id), file, null, cancellationToken);

    /// <summary>
    /// Add a photo to a vehicle, by the same rules, with its small picture for the lists: at most 200 KB, 400 on
    /// <c>thumbnail</c> otherwise. Not to an archived vehicle (400 on <c>file</c>).
    /// </summary>
    [Authorize(Policy = Permissions.VehicleWrite)]
    [HttpPost("vehicles/{id:guid}/files")]
    [RequestSizeLimit(_maxRequestSize)]
    [ProducesResponseType<FileResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public Task<ActionResult<FileResponse>> AddToVehicle(Guid id, IFormFile? file, IFormFile? thumbnail, CancellationToken cancellationToken) =>
        AddAsync(FileOwner.Vehicle(id), file, thumbnail, cancellationToken);

    /// <summary>The picture itself, for whoever sees its entry, record or vehicle; with <c>size=small</c> the small one of a vehicle's photo.</summary>
    [Authorize(Policy = Permissions.VehicleRead)]
    [HttpGet("files/{id:guid}")]
    [Produces("image/jpeg", "image/png")]
    [ProducesResponseType<Stream>(StatusCodes.Status200OK, "image/jpeg", "image/png")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<FileStreamResult> Open(Guid id, [FromQuery] string? size, CancellationToken cancellationToken)
    {
        var file = await openFile.ExecuteAsync(id, size, cancellationToken);

        // Never read as anything but the picture it is, and kept by no cache: who may open it can change.
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "no-store";
        return File(file.Content, file.ContentType, file.FileName); // Disposes the stream after sending.
    }

    /// <summary>Remove a picture from its entry, record or vehicle; who may, as for adding one.</summary>
    [Authorize(Policy = Permissions.VehicleRead)]
    [HttpPost("files/{id:guid}/remove")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> Remove(Guid id, CancellationToken cancellationToken)
    {
        await removeFile.ExecuteAsync(id, cancellationToken);
        return NoContent();
    }

    private async Task<ActionResult<FileResponse>> AddAsync(FileOwner owner, IFormFile? file, IFormFile? thumbnail, CancellationToken cancellationToken)
    {
        await using var content = file?.OpenReadStream();
        await using var small = thumbnail?.OpenReadStream();
        var added = await addFile.ExecuteAsync(owner, Uploaded(file, content), Uploaded(thumbnail, small), cancellationToken);
        return CreatedAtAction(nameof(Open), new { id = added.Id }, added);
    }

    private static UploadedFile? Uploaded(IFormFile? file, Stream? content) =>
        file is null || content is null ? null : new UploadedFile(file.FileName, file.Length, content);
}
