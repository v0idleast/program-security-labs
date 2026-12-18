using Microsoft.AspNetCore.Mvc;
using StudyForge.Api.Filters;
using StudyForge.Application.Documents;
using StudyForge.Application.ImportExport;

namespace StudyForge.Api.Controllers;

/// <summary>Decks as files: export of own decks, import into own decks.</summary>
[ApiController]
[Route("api/decks")]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class ImportExportController(ImportExportService importExportService) : ControllerBase
{
    private const long MultipartOverheadBytes = 64 * 1024;
    private const long MaxRequestBytes = ImportExportService.MaxFileBytes + MultipartOverheadBytes;

    /// <summary>Downloads one of the caller's decks as JSON (deck details and cards) or CSV (cards only).</summary>
    [HttpGet("{id:guid}/export")]
    [Produces("application/json", "text/csv")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Export(Guid id, [FromQuery] DeckFileFormat format, CancellationToken cancellationToken)
    {
        var file = await importExportService.ExportAsync(id, format, cancellationToken);
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "no-store";
        return File(file.Content, file.ContentType, file.FileName);
    }

    /// <summary>
    /// Imports cards from a .json or .csv file (up to 5 MB and 2000 cards) into a new deck, or into <paramref name="deckId"/>.
    /// Wrong and repeated records are skipped and reported; with <paramref name="dryRun"/> nothing is saved.
    /// </summary>
    /// <param name="file">The file.</param>
    /// <param name="deckId">Own deck to add the cards to.</param>
    /// <param name="title">Title of the new deck; taken from the file if left out.</param>
    /// <param name="dryRun">Only check the file.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    [HttpPost("import")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxRequestBytes)]
    [UploadSizeGuard(Message = ImportExportService.TooLargeMessage)]
    [ProducesResponseType<ImportResultDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ImportResultDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge)]
    public async Task<ActionResult<ImportResultDto>> Import(
        IFormFile? file, [FromForm] Guid? deckId, [FromForm] string? title, [FromForm] bool dryRun, CancellationToken cancellationToken)
    {
        if (file is null)
        {
            ModelState.AddModelError("file", "Choose a file to import.");
            return ValidationProblem(ModelState);
        }

        await using var content = file.OpenReadStream();
        var result = await importExportService.ImportAsync(
            new ImportRequest(new UploadedFile(file.FileName, file.Length, content), deckId, title, dryRun), cancellationToken);
        return dryRun || deckId is not null ? result : Created($"/api/decks/{result.DeckId}", result);
    }
}
