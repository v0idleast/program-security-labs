using Microsoft.AspNetCore.Mvc;
using StudyForge.Api.Filters;
using StudyForge.Application.Documents;
using StudyForge.Domain.Documents;

namespace StudyForge.Api.Controllers;

/// <summary>
/// Study materials (uploaded PDF/DOCX/TXT files and pasted text) of the signed-in student's decks.
/// Uploads are processed in the background; poll the document until its status is `Chunked` or `Failed`.
/// </summary>
[ApiController]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class DocumentsController(DocumentService documentService) : ControllerBase
{
    /// <summary>Multipart overhead allowed on top of the file itself (boundaries and part headers).</summary>
    private const long MultipartOverheadBytes = 64 * 1024;

    /// <summary>Lists the materials of a deck, newest first.</summary>
    /// <response code="404">No such deck of the caller.</response>
    [HttpGet("api/decks/{deckId:guid}/documents")]
    [ProducesResponseType<IReadOnlyList<DocumentDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<IReadOnlyList<DocumentDto>> List(Guid deckId, CancellationToken cancellationToken) =>
        documentService.ListAsync(deckId, cancellationToken);

    /// <summary>Uploads a PDF, DOCX or TXT file (at most 10 MB) and queues it for text extraction.</summary>
    /// <param name="deckId">Deck to add the material to.</param>
    /// <param name="file">The file (form field `file`).</param>
    /// <param name="cancellationToken">Request cancellation.</param>
    /// <response code="202">Stored and queued; poll `GET /api/documents/{id}`.</response>
    /// <response code="400">Missing, empty or unsupported file, or content that does not match the extension.</response>
    /// <response code="404">No such deck of the caller.</response>
    /// <response code="409">The deck is archived.</response>
    /// <response code="413">The request is larger than the upload limit.</response>
    [HttpPost("api/decks/{deckId:guid}/documents")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(Document.MaxSizeBytes + MultipartOverheadBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = Document.MaxSizeBytes + MultipartOverheadBytes)]
    [UploadSizeGuard]
    [ProducesResponseType<DocumentDto>(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge)]
    public async Task<ActionResult<DocumentDto>> Upload(Guid deckId, IFormFile? file, CancellationToken cancellationToken)
    {
        if (file is null)
        {
            ModelState.AddModelError("file", "Choose a file to upload.");
            return ValidationProblem(ModelState);
        }

        await using var content = file.OpenReadStream();
        var document = await documentService.UploadAsync(deckId, new UploadedFile(file.FileName, file.Length, content), cancellationToken);
        return AcceptedAtAction(nameof(Get), new { id = document.Id }, document);
    }

    /// <summary>Adds pasted lecture text (20–200 000 characters) and queues it for processing.</summary>
    /// <response code="202">Stored and queued; poll `GET /api/documents/{id}`.</response>
    /// <response code="400">Text too short or too long.</response>
    /// <response code="404">No such deck of the caller.</response>
    /// <response code="409">The deck is archived.</response>
    [HttpPost("api/decks/{deckId:guid}/documents/text")]
    [ProducesResponseType<DocumentDto>(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<DocumentDto>> Paste(Guid deckId, PasteTextRequest request, CancellationToken cancellationToken)
    {
        var document = await documentService.PasteAsync(deckId, request, cancellationToken);
        return AcceptedAtAction(nameof(Get), new { id = document.Id }, document);
    }

    /// <summary>Returns a document with its processing status.</summary>
    /// <response code="404">No such document of the caller.</response>
    [HttpGet("api/documents/{id:guid}")]
    [ProducesResponseType<DocumentDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<DocumentDto> Get(Guid id, CancellationToken cancellationToken) =>
        documentService.GetAsync(id, cancellationToken);

    /// <summary>Returns the extracted text chunks of a document in order.</summary>
    /// <response code="404">No such document of the caller.</response>
    [HttpGet("api/documents/{id:guid}/chunks")]
    [ProducesResponseType<IReadOnlyList<ChunkDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<IReadOnlyList<ChunkDto>> Chunks(Guid id, CancellationToken cancellationToken) =>
        documentService.ListChunksAsync(id, cancellationToken);

    /// <summary>Queues a failed document for processing again.</summary>
    /// <response code="202">Queued again.</response>
    /// <response code="404">No such document of the caller.</response>
    /// <response code="409">The document has not failed, or the deck is archived.</response>
    [HttpPost("api/documents/{id:guid}/retry")]
    [ProducesResponseType<DocumentDto>(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<DocumentDto>> Retry(Guid id, CancellationToken cancellationToken) =>
        Accepted(await documentService.RetryAsync(id, cancellationToken));

    /// <summary>Deletes a document, its chunks and the stored file.</summary>
    /// <response code="204">Deleted.</response>
    /// <response code="404">No such document of the caller.</response>
    /// <response code="409">Being processed right now, or the deck is archived.</response>
    [HttpDelete("api/documents/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await documentService.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
