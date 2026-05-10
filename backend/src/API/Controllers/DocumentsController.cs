using FormaOnly.API.Services;
using Microsoft.AspNetCore.Mvc;

namespace FormaOnly.API.Controllers;

[ApiController]
[Route("api/v1/documents")]
public sealed class DocumentsController : ControllerBase
{
    private readonly DocumentCatalogService _catalogService;

    public DocumentsController(DocumentCatalogService catalogService)
    {
        _catalogService = catalogService;
    }

    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyCollection<DocumentSummary>> GetDocuments([FromQuery] bool includeDeleted = false)
    {
        return Ok(_catalogService.GetDocuments(includeDeleted));
    }

    [HttpGet("{documentId:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<DocumentDetails> GetDocument(Guid documentId)
    {
        var document = _catalogService.GetDocument(documentId);
        return document is null ? NotFound() : Ok(document);
    }

    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    public ActionResult<DocumentDetails> CreateDocument([FromBody] CreateDocumentRequest? request)
    {
        var document = _catalogService.CreateDocument(request?.Name, request?.User);
        return CreatedAtAction(nameof(GetDocument), new { documentId = document.Id }, document);
    }

    [HttpPost("{documentId:guid}/duplicate")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<DocumentDetails> DuplicateDocument(Guid documentId, [FromBody] DuplicateDocumentRequest? request)
    {
        var document = _catalogService.DuplicateDocument(documentId, request?.Name, request?.User);
        return document is null
            ? NotFound()
            : CreatedAtAction(nameof(GetDocument), new { documentId = document.Id }, document);
    }

    [HttpPost("upload")]
    [RequestSizeLimit(100_000_000)]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<DocumentDetails>> UploadDocument([FromForm] UploadDocumentRequest request)
    {
        if (request.File is null || request.File.Length == 0)
        {
            return BadRequest("Debe adjuntar un archivo.");
        }

        await using var stream = request.File.OpenReadStream();
        using var memoryStream = new MemoryStream();
        await stream.CopyToAsync(memoryStream);

        var document = _catalogService.CreateDocumentFromUpload(request.File.FileName, memoryStream.ToArray(), request.User);
        return CreatedAtAction(nameof(GetDocument), new { documentId = document.Id }, document);
    }

    [HttpDelete("{documentId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult DeleteDocument(Guid documentId, [FromQuery] string? user = null)
    {
        return _catalogService.DeleteDocument(documentId, user) ? NoContent() : NotFound();
    }

    [HttpPost("{documentId:guid}/restore")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult RestoreDocument(Guid documentId, [FromBody] RestoreDocumentRequest? request)
    {
        return _catalogService.RestoreDocument(documentId, request?.User) ? NoContent() : NotFound();
    }

    [HttpGet("{documentId:guid}/versions")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyCollection<DocumentVersionDetails>> GetVersions(Guid documentId)
    {
        return Ok(_catalogService.GetVersions(documentId));
    }

    [HttpPost("{documentId:guid}/versions/upload")]
    [RequestSizeLimit(100_000_000)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<DocumentVersionDetails>> UploadVersion(Guid documentId, [FromForm] UploadDocumentRequest request)
    {
        if (request.File is null || request.File.Length == 0)
        {
            return BadRequest("Debe adjuntar un archivo.");
        }

        await using var stream = request.File.OpenReadStream();
        using var memoryStream = new MemoryStream();
        await stream.CopyToAsync(memoryStream);

        var version = _catalogService.AddVersionFromUpload(documentId, request.File.FileName, memoryStream.ToArray(), request.User);
        return Ok(version);
    }

    [HttpPost("{documentId:guid}/versions/{versionNumber:int}/restore")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<DocumentVersionDetails> RestoreVersion(Guid documentId, int versionNumber, [FromBody] RestoreDocumentRequest? request)
    {
        var version = _catalogService.RestoreVersion(documentId, versionNumber, request?.User);
        return version is null ? NotFound() : Ok(version);
    }

    [HttpGet("{documentId:guid}/history")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyCollection<DocumentHistoryEntry>> GetHistory(Guid documentId)
    {
        return Ok(_catalogService.GetHistory(documentId));
    }
}

public sealed class CreateDocumentRequest
{
    public string? Name { get; set; }
    public string? User { get; set; }
}

public sealed class RestoreDocumentRequest
{
    public string? User { get; set; }
}

public sealed class DuplicateDocumentRequest
{
    public string? Name { get; set; }
    public string? User { get; set; }
}

public sealed class UploadDocumentRequest
{
    public IFormFile? File { get; set; }
    public string? User { get; set; }
}