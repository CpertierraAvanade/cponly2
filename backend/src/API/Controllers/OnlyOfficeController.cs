using Microsoft.AspNetCore.Mvc;

namespace FormaOnly.API.Controllers;

[ApiController]
[Route("api/v1/onlyoffice")]
public class OnlyOfficeController : ControllerBase
{
    private static readonly Dictionary<Guid, int> DocumentVersions = new();

    private readonly IConfiguration _configuration;
    private readonly IWebHostEnvironment _environment;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<OnlyOfficeController> _logger;

    public OnlyOfficeController(
        IConfiguration configuration,
        IWebHostEnvironment environment,
        IHttpClientFactory httpClientFactory,
        ILogger<OnlyOfficeController> logger)
    {
        _configuration = configuration;
        _environment = environment;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    [HttpGet("config/{documentId:guid}")]
    public IActionResult GetConfig(Guid documentId)
    {
        var backendPublicBaseUrl = _configuration["OnlyOffice:BackendPublicBaseUrl"];
        if (string.IsNullOrWhiteSpace(backendPublicBaseUrl))
        {
            return Problem("Falta la configuración OnlyOffice:BackendPublicBaseUrl.");
        }

        var version = GetDocumentVersion(documentId);
        var fileUrl = $"{backendPublicBaseUrl}/api/v1/onlyoffice/files/{documentId}";
        var callbackUrl = $"{backendPublicBaseUrl}/api/v1/onlyoffice/callback/{documentId}";

        var config = new OnlyOfficeEditorConfig
        {
            Document = new OnlyOfficeDocumentConfig
            {
                FileType = "docx",
                Key = $"doc-{documentId}-v{version}",
                Title = "demo.docx",
                Url = fileUrl
            },
            DocumentType = "word",
            EditorConfig = new OnlyOfficeEditorSettings
            {
                CallbackUrl = callbackUrl,
                Mode = "edit",
                User = new OnlyOfficeUserConfig
                {
                    Id = "1",
                    Name = "Administrador"
                }
            }
        };

        return Ok(config);
    }

    [HttpGet("files/{documentId:guid}")]
    public IActionResult GetFile(Guid documentId)
    {
        var path = GetStoredFilePath(documentId);

        if (!System.IO.File.Exists(path))
        {
            path = GetSeedFilePath();
        }

        if (!System.IO.File.Exists(path))
        {
            return NotFound("No existe el archivo de prueba.");
        }

        var bytes = System.IO.File.ReadAllBytes(path);

        return File(
            bytes,
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            "demo.docx");
    }

    [HttpPost("callback/{documentId:guid}")]
    public async Task<IActionResult> Callback(Guid documentId, [FromBody] OnlyOfficeCallbackRequest request)
    {
        _logger.LogInformation(
            "Callback recibido para {DocumentId}. Status: {Status}, Url: {Url}",
            documentId,
            request.Status,
            request.Url);

        if (request.Status is not (2 or 6))
        {
            return Ok(new { error = 0 });
        }

        if (string.IsNullOrWhiteSpace(request.Url))
        {
            return Ok(new { error = 0 });
        }

        var client = _httpClientFactory.CreateClient();
        var fileBytes = await client.GetByteArrayAsync(request.Url);

        Directory.CreateDirectory(GetStorageDirectory());

        var targetPath = GetStoredFilePath(documentId);
        await System.IO.File.WriteAllBytesAsync(targetPath, fileBytes);

        BumpDocumentVersion(documentId);

        return Ok(new { error = 0 });
    }

    private string GetStorageDirectory()
    {
        return Path.Combine(_environment.ContentRootPath, "App_Data");
    }

    private string GetSeedFilePath()
    {
        return Path.Combine(GetStorageDirectory(), "demo.docx");
    }

    private string GetStoredFilePath(Guid documentId)
    {
        return Path.Combine(GetStorageDirectory(), $"{documentId}.docx");
    }

    private int GetDocumentVersion(Guid documentId)
    {
        if (!DocumentVersions.TryGetValue(documentId, out var version))
        {
            version = 1;
            DocumentVersions[documentId] = version;
        }

        return version;
    }

    private void BumpDocumentVersion(Guid documentId)
    {
        DocumentVersions[documentId] = GetDocumentVersion(documentId) + 1;
    }
}

public sealed class OnlyOfficeEditorConfig
{
    public OnlyOfficeDocumentConfig Document { get; set; } = new();
    public string DocumentType { get; set; } = "word";
    public OnlyOfficeEditorSettings EditorConfig { get; set; } = new();
}

public sealed class OnlyOfficeDocumentConfig
{
    public string FileType { get; set; } = "docx";
    public string Key { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
}

public sealed class OnlyOfficeEditorSettings
{
    public string CallbackUrl { get; set; } = string.Empty;
    public string Mode { get; set; } = "edit";
    public OnlyOfficeUserConfig User { get; set; } = new();
}

public sealed class OnlyOfficeUserConfig
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}

public sealed class OnlyOfficeCallbackRequest
{
    public int Status { get; set; }
    public string? Url { get; set; }
    public string? Key { get; set; }
}