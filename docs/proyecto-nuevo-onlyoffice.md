# Guia desde proyecto nuevo

Esta guia esta pensada para partir de:

- un proyecto nuevo ASP.NET Core Web API en backend/src/API
- un proyecto nuevo Angular basado en modulos en frontend

El objetivo es que puedas seguir un orden exacto de creacion o modificacion de archivos, copiando el codigo y diferenciando claramente lo que se inserta gracias a comentarios dentro de los bloques.

## Orden exacto

1. Modificar backend/src/API/Program.cs
2. Modificar backend/src/API/appsettings.Development.json
3. Crear backend/src/API/Services/DocumentCatalogService.cs
4. Crear backend/src/API/Controllers/DocumentsController.cs
5. Crear backend/src/API/Controllers/OnlyOfficeController.cs
6. Modificar frontend/package.json
7. Modificar frontend/src/app/app-routing.module.ts
8. Modificar frontend/src/app/app.module.ts
9. Crear frontend/src/app/onlyoffice-page.component.ts
10. Crear frontend/src/app/onlyoffice-page.component.html
11. Crear frontend/src/app/onlyoffice-page.component.scss
12. Crear manualmente backend/src/API/App_Data/demo.docx

## 1. Modificar backend/src/API/Program.cs

Accion: reemplazar el contenido del fichero.

```csharp
using FormaOnly.API.Services;

var builder = WebApplication.CreateBuilder(args);

// Registro base de MVC y Swagger para exponer y probar los endpoints.
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// HttpClient se usa para descargar el binario final que ONLYOFFICE publica en el callback.
builder.Services.AddHttpClient();

// Este servicio mantiene el catalogo JSON, las versiones, el historico y la papelera.
builder.Services.AddSingleton<DocumentCatalogService>();

// CORS permite que Angular en desarrollo llame al API desde localhost y 127.0.0.1.
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAngular", policy =>
        policy.WithOrigins(
                  "http://localhost:4200",
                  "http://127.0.0.1:4200",
                  "http://localhost:4201",
                  "http://127.0.0.1:4201")
              .AllowAnyHeader()
              .AllowAnyMethod());
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("AllowAngular");
app.UseAuthorization();
app.MapControllers();
await app.RunAsync();
```

## 2. Modificar backend/src/API/appsettings.Development.json

Accion: reemplazar el contenido del fichero.

Nota: el bloque se muestra como jsonc para poder comentarlo. Si lo pegas como JSON estricto, elimina las lineas que empiezan por //.

```jsonc
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "OnlyOffice": {
    // URL del frontend Angular en desarrollo.
    "FrontendBaseUrl": "http://localhost:4200",

    // URL que el contenedor Docker debe usar para volver al host Windows.
    "BackendPublicBaseUrl": "http://host.docker.internal:5020",

    // URL local del Document Server.
    "DocumentServerInternalUrl": "http://localhost:8083",

    // Activa la firma JWT del payload enviado al editor.
    "JwtEnabled": true,

    // Debe coincidir con el secreto configurado en el contenedor de ONLYOFFICE.
    "JwtSecret": "onlyoffice-secret-key"
  }
}
```

## 3. Crear backend/src/API/Services/DocumentCatalogService.cs

Accion: crear el fichero.

```csharp
using System.Text.Json;

namespace FormaOnly.API.Services;

public sealed class DocumentCatalogService
{
    private const string SystemUser = "system";

    // El catalogo se serializa en JSON legible para poder inspeccionarlo a mano.
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    private readonly IWebHostEnvironment _environment;
    private readonly object _syncRoot = new();

    public DocumentCatalogService(IWebHostEnvironment environment)
    {
        _environment = environment;
    }

    // Devuelve el listado de documentos, con opcion de incluir la papelera.
    public IReadOnlyCollection<DocumentSummary> GetDocuments(bool includeDeleted = false)
    {
        lock (_syncRoot)
        {
            var catalog = LoadCatalog();

            return catalog.Documents
                .Where(document => includeDeleted || !document.IsDeleted)
                .OrderByDescending(document => document.UpdatedAtUtc)
                .Select(ToSummary)
                .ToArray();
        }
    }

    public DocumentDetails? GetDocument(Guid documentId)
    {
        lock (_syncRoot)
        {
            var catalog = LoadCatalog();
            var document = catalog.Documents.SingleOrDefault(item => item.Id == documentId);

            return document is null ? null : ToDetails(document);
        }
    }

    // Si el documento no existe todavia, lo inicializa desde demo.docx.
    public DocumentDetails EnsureDocument(Guid documentId, string? name = null, string? user = null)
    {
        lock (_syncRoot)
        {
            var catalog = LoadCatalog();
            var document = catalog.Documents.SingleOrDefault(item => item.Id == documentId);

            if (document is null)
            {
                Directory.CreateDirectory(GetDocumentVersionsDirectory(documentId));

                var seedFilePath = GetSeedFilePath();
                if (!File.Exists(seedFilePath))
                {
                    throw new FileNotFoundException("No existe el archivo semilla demo.docx.", seedFilePath);
                }

                var now = DateTime.UtcNow;
                var normalizedName = string.IsNullOrWhiteSpace(name) ? "demo.docx" : name.Trim();
                var firstVersionPath = GetVersionFilePath(documentId, 1);
                File.Copy(seedFilePath, firstVersionPath, true);

                var fileInfo = new FileInfo(firstVersionPath);
                document = new DocumentRecord
                {
                    Id = documentId,
                    Name = normalizedName,
                    CurrentVersionNumber = 1,
                    CreatedAtUtc = now,
                    UpdatedAtUtc = now,
                    Versions =
                    [
                        new DocumentVersionRecord
                        {
                            VersionNumber = 1,
                            FileName = normalizedName,
                            RelativePath = GetRelativeVersionPath(documentId, 1),
                            SizeInBytes = fileInfo.Length,
                            CreatedAtUtc = now,
                            CreatedBy = user ?? SystemUser,
                            Source = "seed"
                        }
                    ],
                    History =
                    [
                        new DocumentHistoryRecord
                        {
                            Id = Guid.NewGuid(),
                            Type = "created",
                            VersionNumber = 1,
                            User = user ?? SystemUser,
                            Details = "Documento inicializado desde demo.docx.",
                            OccurredAtUtc = now
                        }
                    ]
                };

                catalog.Documents.Add(document);
                SaveCatalog(catalog);
            }

            return ToDetails(document);
        }
    }

    // Crea un documento nuevo vacio a partir de la semilla.
    public DocumentDetails CreateDocument(string? name = null, string? user = null)
    {
        return EnsureDocument(Guid.NewGuid(), name, user);
    }

    // Crea un documento nuevo usando un archivo subido por el usuario.
    public DocumentDetails CreateDocumentFromUpload(string fileName, byte[] content, string? user = null)
    {
        lock (_syncRoot)
        {
            var catalog = LoadCatalog();
            var documentId = Guid.NewGuid();
            var now = DateTime.UtcNow;
            var normalizedName = NormalizeFileName(fileName);
            var firstVersionPath = GetVersionFilePath(documentId, 1);

            Directory.CreateDirectory(GetDocumentVersionsDirectory(documentId));
            File.WriteAllBytes(firstVersionPath, content);

            var fileInfo = new FileInfo(firstVersionPath);
            var document = new DocumentRecord
            {
                Id = documentId,
                Name = normalizedName,
                CurrentVersionNumber = 1,
                CreatedAtUtc = now,
                UpdatedAtUtc = now,
                Versions =
                [
                    new DocumentVersionRecord
                    {
                        VersionNumber = 1,
                        FileName = normalizedName,
                        RelativePath = GetRelativeVersionPath(documentId, 1),
                        SizeInBytes = fileInfo.Length,
                        CreatedAtUtc = now,
                        CreatedBy = user ?? SystemUser,
                        Source = "upload"
                    }
                ],
                History =
                [
                    new DocumentHistoryRecord
                    {
                        Id = Guid.NewGuid(),
                        Type = "created",
                        VersionNumber = 1,
                        User = user ?? SystemUser,
                        Details = "Documento creado desde un archivo subido.",
                        OccurredAtUtc = now
                    }
                ]
            };

            catalog.Documents.Add(document);
            SaveCatalog(catalog);

            return ToDetails(document);
        }
    }

    // Implementa Guardar como copiando la version actual a un documento nuevo.
    public DocumentDetails? DuplicateDocument(Guid documentId, string? name = null, string? user = null)
    {
        lock (_syncRoot)
        {
            var catalog = LoadCatalog();
            var sourceDocument = catalog.Documents.SingleOrDefault(item => item.Id == documentId);
            if (sourceDocument is null)
            {
                return null;
            }

            var currentVersion = sourceDocument.Versions.SingleOrDefault(item => item.VersionNumber == sourceDocument.CurrentVersionNumber);
            if (currentVersion is null)
            {
                return null;
            }

            var sourcePath = GetAbsolutePath(currentVersion.RelativePath);
            if (!File.Exists(sourcePath))
            {
                return null;
            }

            var duplicateContent = File.ReadAllBytes(sourcePath);
            var duplicateName = string.IsNullOrWhiteSpace(name) ? BuildCopyName(sourceDocument.Name) : NormalizeFileName(name);
            var duplicatedDocument = CreateDocumentFromBytes(catalog, duplicateName, duplicateContent, user, "save-as", "Documento creado con Guardar como.");

            sourceDocument.History.Add(new DocumentHistoryRecord
            {
                Id = Guid.NewGuid(),
                Type = "save-as",
                VersionNumber = sourceDocument.CurrentVersionNumber,
                User = user ?? SystemUser,
                Details = $"Se genero una copia como {duplicatedDocument.Name}.",
                OccurredAtUtc = DateTime.UtcNow
            });
            sourceDocument.UpdatedAtUtc = DateTime.UtcNow;

            SaveCatalog(catalog);
            return ToDetails(duplicatedDocument);
        }
    }

    // Mueve el documento a papelera sin borrar sus binarios.
    public bool DeleteDocument(Guid documentId, string? user = null)
    {
        lock (_syncRoot)
        {
            var catalog = LoadCatalog();
            var document = catalog.Documents.SingleOrDefault(item => item.Id == documentId);
            if (document is null || document.IsDeleted)
            {
                return false;
            }

            document.IsDeleted = true;
            document.UpdatedAtUtc = DateTime.UtcNow;
            document.DeletedAtUtc = document.UpdatedAtUtc;
            document.History.Add(new DocumentHistoryRecord
            {
                Id = Guid.NewGuid(),
                Type = "deleted",
                VersionNumber = document.CurrentVersionNumber,
                User = user ?? SystemUser,
                Details = "Documento marcado como eliminado.",
                OccurredAtUtc = document.UpdatedAtUtc
            });

            SaveCatalog(catalog);
            return true;
        }
    }

    // Saca el documento de papelera.
    public bool RestoreDocument(Guid documentId, string? user = null)
    {
        lock (_syncRoot)
        {
            var catalog = LoadCatalog();
            var document = catalog.Documents.SingleOrDefault(item => item.Id == documentId);
            if (document is null || !document.IsDeleted)
            {
                return false;
            }

            document.IsDeleted = false;
            document.DeletedAtUtc = null;
            document.UpdatedAtUtc = DateTime.UtcNow;
            document.History.Add(new DocumentHistoryRecord
            {
                Id = Guid.NewGuid(),
                Type = "restored",
                VersionNumber = document.CurrentVersionNumber,
                User = user ?? SystemUser,
                Details = "Documento restaurado desde borrado lógico.",
                OccurredAtUtc = document.UpdatedAtUtc
            });

            SaveCatalog(catalog);
            return true;
        }
    }

    // Agrega una nueva version del documento, usada tanto para upload como para callback de ONLYOFFICE.
    public DocumentVersionDetails AddVersion(Guid documentId, byte[] content, string? name = null, string source = "manual", string? user = null)
    {
        lock (_syncRoot)
        {
            var catalog = LoadCatalog();
            var document = catalog.Documents.SingleOrDefault(item => item.Id == documentId);
            if (document is null)
            {
                throw new InvalidOperationException($"No existe el documento {documentId}.");
            }

            var versionNumber = document.CurrentVersionNumber + 1;
            var normalizedName = string.IsNullOrWhiteSpace(name) ? document.Name : name.Trim();
            var versionPath = GetVersionFilePath(documentId, versionNumber);

            Directory.CreateDirectory(GetDocumentVersionsDirectory(documentId));
            File.WriteAllBytes(versionPath, content);

            var now = DateTime.UtcNow;
            var fileInfo = new FileInfo(versionPath);

            var version = new DocumentVersionRecord
            {
                VersionNumber = versionNumber,
                FileName = normalizedName,
                RelativePath = GetRelativeVersionPath(documentId, versionNumber),
                SizeInBytes = fileInfo.Length,
                CreatedAtUtc = now,
                CreatedBy = user ?? SystemUser,
                Source = source
            };

            document.Name = normalizedName;
            document.CurrentVersionNumber = versionNumber;
            document.UpdatedAtUtc = now;
            document.Versions.Add(version);
            document.History.Add(new DocumentHistoryRecord
            {
                Id = Guid.NewGuid(),
                Type = "version-created",
                VersionNumber = versionNumber,
                User = user ?? SystemUser,
                Details = $"Se creó la versión {versionNumber} desde {source}.",
                OccurredAtUtc = now
            });

            SaveCatalog(catalog);
            return ToVersionDetails(version);
        }
    }

    public DocumentVersionDetails AddVersionFromUpload(Guid documentId, string fileName, byte[] content, string? user = null)
    {
        return AddVersion(documentId, content, NormalizeFileName(fileName), "upload", user);
    }

    // Restaura una version antigua creando una nueva version activa.
    public DocumentVersionDetails? RestoreVersion(Guid documentId, int versionNumber, string? user = null)
    {
        lock (_syncRoot)
        {
            var catalog = LoadCatalog();
            var document = catalog.Documents.SingleOrDefault(item => item.Id == documentId);
            if (document is null)
            {
                return null;
            }

            var sourceVersion = document.Versions.SingleOrDefault(item => item.VersionNumber == versionNumber);
            if (sourceVersion is null)
            {
                return null;
            }

            var sourcePath = GetAbsolutePath(sourceVersion.RelativePath);
            if (!File.Exists(sourcePath))
            {
                return null;
            }

            var restoredVersionNumber = document.CurrentVersionNumber + 1;
            var targetPath = GetVersionFilePath(documentId, restoredVersionNumber);
            Directory.CreateDirectory(GetDocumentVersionsDirectory(documentId));
            File.Copy(sourcePath, targetPath, true);

            var now = DateTime.UtcNow;
            var fileInfo = new FileInfo(targetPath);
            var restoredVersion = new DocumentVersionRecord
            {
                VersionNumber = restoredVersionNumber,
                FileName = sourceVersion.FileName,
                RelativePath = GetRelativeVersionPath(documentId, restoredVersionNumber),
                SizeInBytes = fileInfo.Length,
                CreatedAtUtc = now,
                CreatedBy = user ?? SystemUser,
                Source = $"restore:v{versionNumber}"
            };

            document.Name = sourceVersion.FileName;
            document.CurrentVersionNumber = restoredVersionNumber;
            document.IsDeleted = false;
            document.DeletedAtUtc = null;
            document.UpdatedAtUtc = now;
            document.Versions.Add(restoredVersion);
            document.History.Add(new DocumentHistoryRecord
            {
                Id = Guid.NewGuid(),
                Type = "version-restored",
                VersionNumber = restoredVersionNumber,
                User = user ?? SystemUser,
                Details = $"Se restauró la versión {versionNumber} como nueva versión {restoredVersionNumber}.",
                OccurredAtUtc = now
            });

            SaveCatalog(catalog);
            return ToVersionDetails(restoredVersion);
        }
    }

    public IReadOnlyCollection<DocumentVersionDetails> GetVersions(Guid documentId)
    {
        lock (_syncRoot)
        {
            var catalog = LoadCatalog();
            var document = catalog.Documents.SingleOrDefault(item => item.Id == documentId);

            return document is null
                ? Array.Empty<DocumentVersionDetails>()
                : document.Versions
                    .OrderByDescending(version => version.VersionNumber)
                    .Select(ToVersionDetails)
                    .ToArray();
        }
    }

    public IReadOnlyCollection<DocumentHistoryEntry> GetHistory(Guid documentId)
    {
        lock (_syncRoot)
        {
            var catalog = LoadCatalog();
            var document = catalog.Documents.SingleOrDefault(item => item.Id == documentId);

            return document is null
                ? Array.Empty<DocumentHistoryEntry>()
                : document.History
                    .OrderByDescending(entry => entry.OccurredAtUtc)
                    .Select(ToHistoryEntry)
                    .ToArray();
        }
    }

    public string? GetCurrentFilePath(Guid documentId)
    {
        lock (_syncRoot)
        {
            var catalog = LoadCatalog();
            var document = catalog.Documents.SingleOrDefault(item => item.Id == documentId);
            if (document is null || document.Versions.Count == 0)
            {
                return null;
            }

            var currentVersion = document.Versions.Single(item => item.VersionNumber == document.CurrentVersionNumber);
            return GetAbsolutePath(currentVersion.RelativePath);
        }
    }

    public string GetSeedFilePath()
    {
        return Path.Combine(GetAppDataDirectory(), "demo.docx");
    }

    private CatalogStore LoadCatalog()
    {
        Directory.CreateDirectory(GetAppDataDirectory());
        var filePath = GetCatalogFilePath();

        if (!File.Exists(filePath))
        {
            return new CatalogStore();
        }

        var json = File.ReadAllText(filePath);
        if (string.IsNullOrWhiteSpace(json))
        {
            return new CatalogStore();
        }

        return JsonSerializer.Deserialize<CatalogStore>(json, SerializerOptions) ?? new CatalogStore();
    }

    private void SaveCatalog(CatalogStore catalog)
    {
        Directory.CreateDirectory(GetAppDataDirectory());
        var json = JsonSerializer.Serialize(catalog, SerializerOptions);
        File.WriteAllText(GetCatalogFilePath(), json);
    }

    private string GetCatalogFilePath()
    {
        return Path.Combine(GetAppDataDirectory(), "documents.catalog.json");
    }

    private string GetAppDataDirectory()
    {
        return Path.Combine(_environment.ContentRootPath, "App_Data");
    }

    private string GetDocumentVersionsDirectory(Guid documentId)
    {
        return Path.Combine(GetAppDataDirectory(), "Documents", documentId.ToString(), "Versions");
    }

    private string GetVersionFilePath(Guid documentId, int versionNumber)
    {
        return Path.Combine(GetDocumentVersionsDirectory(documentId), $"v{versionNumber}.docx");
    }

    private static string GetRelativeVersionPath(Guid documentId, int versionNumber)
    {
        return Path.Combine("Documents", documentId.ToString(), "Versions", $"v{versionNumber}.docx");
    }

    private string GetAbsolutePath(string relativePath)
    {
        return Path.Combine(GetAppDataDirectory(), relativePath);
    }

    // Helper interno para centralizar la creacion de documentos binarios nuevos.
    private DocumentRecord CreateDocumentFromBytes(CatalogStore catalog, string fileName, byte[] content, string? user, string source, string createdDetails)
    {
        var documentId = Guid.NewGuid();
        var now = DateTime.UtcNow;
        var normalizedName = NormalizeFileName(fileName);
        var firstVersionPath = GetVersionFilePath(documentId, 1);

        Directory.CreateDirectory(GetDocumentVersionsDirectory(documentId));
        File.WriteAllBytes(firstVersionPath, content);

        var fileInfo = new FileInfo(firstVersionPath);
        var document = new DocumentRecord
        {
            Id = documentId,
            Name = normalizedName,
            CurrentVersionNumber = 1,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
            Versions =
            [
                new DocumentVersionRecord
                {
                    VersionNumber = 1,
                    FileName = normalizedName,
                    RelativePath = GetRelativeVersionPath(documentId, 1),
                    SizeInBytes = fileInfo.Length,
                    CreatedAtUtc = now,
                    CreatedBy = user ?? SystemUser,
                    Source = source
                }
            ],
            History =
            [
                new DocumentHistoryRecord
                {
                    Id = Guid.NewGuid(),
                    Type = "created",
                    VersionNumber = 1,
                    User = user ?? SystemUser,
                    Details = createdDetails,
                    OccurredAtUtc = now
                }
            ]
        };

        catalog.Documents.Add(document);
        return document;
    }

    private static string NormalizeFileName(string fileName)
    {
        return string.IsNullOrWhiteSpace(fileName) ? "documento.docx" : Path.GetFileName(fileName.Trim());
    }

    private static string BuildCopyName(string originalFileName)
    {
        var normalizedName = NormalizeFileName(originalFileName);
        var extension = Path.GetExtension(normalizedName);
        var fileNameWithoutExtension = Path.GetFileNameWithoutExtension(normalizedName);

        return string.IsNullOrWhiteSpace(extension)
            ? $"{fileNameWithoutExtension}-copia"
            : $"{fileNameWithoutExtension}-copia{extension}";
    }

    private static DocumentSummary ToSummary(DocumentRecord document)
    {
        return new DocumentSummary(
            document.Id,
            document.Name,
            document.CurrentVersionNumber,
            document.IsDeleted,
            document.CreatedAtUtc,
            document.UpdatedAtUtc);
    }

    private static DocumentDetails ToDetails(DocumentRecord document)
    {
        return new DocumentDetails(
            document.Id,
            document.Name,
            document.CurrentVersionNumber,
            document.IsDeleted,
            document.CreatedAtUtc,
            document.UpdatedAtUtc,
            document.Versions
                .OrderByDescending(version => version.VersionNumber)
                .Select(ToVersionDetails)
                .ToArray(),
            document.History
                .OrderByDescending(entry => entry.OccurredAtUtc)
                .Select(ToHistoryEntry)
                .ToArray());
    }

    private static DocumentVersionDetails ToVersionDetails(DocumentVersionRecord version)
    {
        return new DocumentVersionDetails(
            version.VersionNumber,
            version.FileName,
            version.SizeInBytes,
            version.Source,
            version.CreatedBy,
            version.CreatedAtUtc);
    }

    private static DocumentHistoryEntry ToHistoryEntry(DocumentHistoryRecord entry)
    {
        return new DocumentHistoryEntry(
            entry.Id,
            entry.Type,
            entry.VersionNumber,
            entry.User,
            entry.Details,
            entry.OccurredAtUtc);
    }
}

public sealed class CatalogStore
{
    public List<DocumentRecord> Documents { get; set; } = [];
}

public sealed class DocumentRecord
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int CurrentVersionNumber { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public DateTime? DeletedAtUtc { get; set; }
    public List<DocumentVersionRecord> Versions { get; set; } = [];
    public List<DocumentHistoryRecord> History { get; set; } = [];
}

public sealed class DocumentVersionRecord
{
    public int VersionNumber { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string RelativePath { get; set; } = string.Empty;
    public long SizeInBytes { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
}

public sealed class DocumentHistoryRecord
{
    public Guid Id { get; set; }
    public string Type { get; set; } = string.Empty;
    public int? VersionNumber { get; set; }
    public string User { get; set; } = string.Empty;
    public string Details { get; set; } = string.Empty;
    public DateTime OccurredAtUtc { get; set; }
}

public sealed record DocumentSummary(
    Guid Id,
    string Name,
    int CurrentVersionNumber,
    bool IsDeleted,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);

public sealed record DocumentDetails(
    Guid Id,
    string Name,
    int CurrentVersionNumber,
    bool IsDeleted,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    IReadOnlyCollection<DocumentVersionDetails> Versions,
    IReadOnlyCollection<DocumentHistoryEntry> History);

public sealed record DocumentVersionDetails(
    int VersionNumber,
    string FileName,
    long SizeInBytes,
    string Source,
    string CreatedBy,
    DateTime CreatedAtUtc);

public sealed record DocumentHistoryEntry(
    Guid Id,
    string Type,
    int? VersionNumber,
    string User,
    string Details,
    DateTime OccurredAtUtc);
```

## 4. Crear backend/src/API/Controllers/DocumentsController.cs

Accion: crear el fichero.

```csharp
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

    // Lista el catalogo y opcionalmente incluye la papelera.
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

    // Crea un documento nuevo a partir de demo.docx.
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    public ActionResult<DocumentDetails> CreateDocument([FromBody] CreateDocumentRequest? request)
    {
        var document = _catalogService.CreateDocument(request?.Name, request?.User);
        return CreatedAtAction(nameof(GetDocument), new { documentId = document.Id }, document);
    }

    // Implementa Guardar como.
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

    // Sube un binario real y lo convierte en documento nuevo.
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

    // Sube un nuevo binario como version adicional del documento actual.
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
```

## 5. Crear backend/src/API/Controllers/OnlyOfficeController.cs

Accion: crear el fichero.

```csharp
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using FormaOnly.API.Services;
using Microsoft.AspNetCore.Mvc;

namespace FormaOnly.API.Controllers;

[ApiController]
[Route("api/v1/onlyoffice")]
public class OnlyOfficeController : ControllerBase
{
    private readonly DocumentCatalogService _catalogService;
    private readonly IConfiguration _configuration;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<OnlyOfficeController> _logger;

    public OnlyOfficeController(
        DocumentCatalogService catalogService,
        IConfiguration configuration,
        IHttpClientFactory httpClientFactory,
        ILogger<OnlyOfficeController> logger)
    {
        _catalogService = catalogService;
        _configuration = configuration;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    // Devuelve la configuracion del editor para el documento seleccionado.
    [HttpGet("config/{documentId:guid}")]
    [ProducesResponseType(typeof(OnlyOfficeEditorConfig), StatusCodes.Status200OK)]
    public IActionResult GetConfig(Guid documentId)
    {
        var backendPublicBaseUrl = _configuration["OnlyOffice:BackendPublicBaseUrl"];
        if (string.IsNullOrWhiteSpace(backendPublicBaseUrl))
        {
            return Problem("Falta la configuración OnlyOffice:BackendPublicBaseUrl.");
        }

        var document = _catalogService.EnsureDocument(documentId, user: "onlyoffice-config");
        var fileUrl = $"{backendPublicBaseUrl}/api/v1/onlyoffice/files/{documentId}";
        var callbackUrl = $"{backendPublicBaseUrl}/api/v1/onlyoffice/callback/{documentId}";

        var config = new OnlyOfficeEditorConfig
        {
            Document = new OnlyOfficeDocumentConfig
            {
                FileType = "docx",
                Key = $"doc-{documentId}-v{document.CurrentVersionNumber}",
                Title = document.Name,
                Url = fileUrl,
                Permissions = new OnlyOfficeDocumentPermissions
                {
                    Copy = true,
                    Download = true,
                    Edit = true,
                    Print = true,
                    Review = true
                }
            },
            DocumentType = "word",
            EditorConfig = new OnlyOfficeEditorSettings
            {
                CallbackUrl = callbackUrl,
                // createUrl habilita el comando Nuevo desde el editor.
                CreateUrl = "/onlyoffice",
                Mode = "edit",
                Customization = new OnlyOfficeEditorCustomization
                {
                    Autosave = true,
                    Forcesave = true
                },
                User = new OnlyOfficeUserConfig
                {
                    Id = "1",
                    Name = "Administrador"
                }
            }
        };

        if (IsJwtEnabled())
        {
            config.Token = GenerateToken(config);
        }

        return Ok(config);
    }

    // Expone el binario que ONLYOFFICE tiene que abrir.
    [HttpGet("files/{documentId:guid}")]
    public IActionResult GetFile(Guid documentId)
    {
        _catalogService.EnsureDocument(documentId, user: "onlyoffice-file");
        var path = _catalogService.GetCurrentFilePath(documentId);

        if (string.IsNullOrWhiteSpace(path) || !System.IO.File.Exists(path))
        {
            path = _catalogService.GetSeedFilePath();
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

    // Recibe el callback de guardado y crea una nueva version del documento.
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
        _catalogService.EnsureDocument(documentId, user: "onlyoffice-callback");
        _catalogService.AddVersion(documentId, fileBytes, source: "onlyoffice-callback", user: "onlyoffice-callback");

        return Ok(new { error = 0 });
    }

    private bool IsJwtEnabled()
    {
        return bool.TryParse(_configuration["OnlyOffice:JwtEnabled"], out var enabled) && enabled;
    }

    // Se firma manualmente porque ONLYOFFICE acepta este secreto local y resulta mas directo para esta integracion.
    private string GenerateToken(OnlyOfficeEditorConfig config)
    {
        var secret = _configuration["OnlyOffice:JwtSecret"];
        if (string.IsNullOrWhiteSpace(secret))
        {
            throw new InvalidOperationException("Falta la configuración OnlyOffice:JwtSecret.");
        }

        var payload = new Dictionary<string, object>
        {
            { "document", new Dictionary<string, object>
                {
                    { "fileType", config.Document.FileType },
                    { "key", config.Document.Key },
                    { "title", config.Document.Title },
                    { "url", config.Document.Url },
                    { "permissions", new Dictionary<string, object>
                        {
                            { "copy", config.Document.Permissions.Copy },
                            { "download", config.Document.Permissions.Download },
                            { "edit", config.Document.Permissions.Edit },
                            { "print", config.Document.Permissions.Print },
                            { "review", config.Document.Permissions.Review }
                        }
                    }
                }
            },
            { "documentType", config.DocumentType },
            { "editorConfig", new Dictionary<string, object>
                {
                    { "callbackUrl", config.EditorConfig.CallbackUrl },
                    { "createUrl", config.EditorConfig.CreateUrl },
                    { "mode", config.EditorConfig.Mode },
                    { "customization", new Dictionary<string, object>
                        {
                            { "autosave", config.EditorConfig.Customization.Autosave },
                            { "forcesave", config.EditorConfig.Customization.Forcesave }
                        }
                    },
                    { "user", new Dictionary<string, object>
                        {
                            { "id", config.EditorConfig.User.Id },
                            { "name", config.EditorConfig.User.Name }
                        }
                    }
                }
            }
        };

        var header = new Dictionary<string, object>
        {
            { "alg", "HS256" },
            { "typ", "JWT" }
        };

        var headerEncoded = Base64UrlEncode(JsonSerializer.SerializeToUtf8Bytes(header));
        var payloadEncoded = Base64UrlEncode(JsonSerializer.SerializeToUtf8Bytes(payload));
        var signatureInput = $"{headerEncoded}.{payloadEncoded}";

        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var signature = hmac.ComputeHash(Encoding.UTF8.GetBytes(signatureInput));

        return $"{signatureInput}.{Base64UrlEncode(signature)}";
    }

    private static string Base64UrlEncode(byte[] data)
    {
        return Convert.ToBase64String(data)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }
}

public sealed class OnlyOfficeEditorConfig
{
    public OnlyOfficeDocumentConfig Document { get; set; } = new();
    public string DocumentType { get; set; } = "word";
    public OnlyOfficeEditorSettings EditorConfig { get; set; } = new();
    public string? Token { get; set; }
}

public sealed class OnlyOfficeDocumentConfig
{
    public string FileType { get; set; } = "docx";
    public string Key { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public OnlyOfficeDocumentPermissions Permissions { get; set; } = new();
}

public sealed class OnlyOfficeDocumentPermissions
{
    public bool Copy { get; set; }
    public bool Download { get; set; }
    public bool Edit { get; set; }
    public bool Print { get; set; }
    public bool Review { get; set; }
}

public sealed class OnlyOfficeEditorSettings
{
    public string CallbackUrl { get; set; } = string.Empty;
    public string CreateUrl { get; set; } = string.Empty;
    public string Mode { get; set; } = "edit";
    public OnlyOfficeEditorCustomization Customization { get; set; } = new();
    public OnlyOfficeUserConfig User { get; set; } = new();
}

public sealed class OnlyOfficeEditorCustomization
{
    [JsonPropertyName("autosave")]
    public bool Autosave { get; set; }

    [JsonPropertyName("forcesave")]
    public bool Forcesave { get; set; }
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
```

## 6. Modificar frontend/package.json

Accion: actualizar dependencias y scripts.

```jsonc
{
  "name": "formaonly-app",
  "version": "0.0.0",
  "scripts": {
    "ng": "ng",
    // ng serve sera suficiente; el host y puerto se pasan al arrancar.
    "start": "ng serve",
    "build": "ng build",
    "watch": "ng build --watch --configuration development",
    "test": "ng test"
  },
  "private": true,
  "dependencies": {
    "@angular/common": "^19.2.0",
    "@angular/compiler": "^19.2.0",
    "@angular/core": "^19.2.0",
    "@angular/forms": "^19.2.0",
    "@angular/platform-browser": "^19.2.0",
    "@angular/platform-browser-dynamic": "^19.2.0",
    "@angular/router": "^19.2.0",
    // Wrapper Angular de ONLYOFFICE.
    "@onlyoffice/document-editor-angular": "^6.5.1",
    "rxjs": "~7.8.0",
    "tslib": "^2.3.0",
    "zone.js": "~0.15.0"
  },
  "devDependencies": {
    "@angular-devkit/build-angular": "^19.2.25",
    "@angular/cli": "^19.2.25",
    "@angular/compiler-cli": "^19.2.0",
    "@types/jasmine": "~5.1.0",
    "jasmine-core": "~5.6.0",
    "karma": "~6.4.0",
    "karma-chrome-launcher": "~3.2.0",
    "karma-coverage": "~2.2.0",
    "karma-jasmine": "~5.1.0",
    "karma-jasmine-html-reporter": "~2.1.0",
    "typescript": "~5.7.2"
  }
}
```

## 7. Modificar frontend/src/app/app-routing.module.ts

Accion: reemplazar el contenido del fichero.

```ts
import { NgModule } from '@angular/core';
import { RouterModule, Routes } from '@angular/router';
import { HomeComponent } from './home.component';
import { OnlyOfficePageComponent } from './onlyoffice-page.component';

const routes: Routes = [
  // Ruta de entrada de la app.
  { path: '', component: HomeComponent },

  // Ruta dedicada al editor y a la gestion documental.
  { path: 'onlyoffice', component: OnlyOfficePageComponent },

  { path: '**', redirectTo: '' }
];

@NgModule({
  imports: [RouterModule.forRoot(routes)],
  exports: [RouterModule]
})
export class AppRoutingModule { }
```

## 8. Modificar frontend/src/app/app.module.ts

Accion: reemplazar el contenido del fichero.

```ts
import { NgModule } from '@angular/core';
import { provideHttpClient } from '@angular/common/http';
import { BrowserModule } from '@angular/platform-browser';
import { DocumentEditorModule } from '@onlyoffice/document-editor-angular';

import { AppRoutingModule } from './app-routing.module';
import { AppComponent } from './app.component';
import { HomeComponent } from './home.component';
import { OnlyOfficePageComponent } from './onlyoffice-page.component';

@NgModule({
  declarations: [
    AppComponent,
    HomeComponent,
    OnlyOfficePageComponent
  ],
  imports: [
    BrowserModule,
    // Importa el wrapper de ONLYOFFICE para poder usar <document-editor>.
    DocumentEditorModule,
    AppRoutingModule
  ],
  // HttpClient se usa para hablar con el API de documentos y ONLYOFFICE.
  providers: [provideHttpClient()],
  bootstrap: [AppComponent]
})
export class AppModule { }
```

## 9. Crear frontend/src/app/onlyoffice-page.component.ts

Accion: crear el fichero.

```ts
import { HttpClient } from '@angular/common/http';
import { Component, OnInit } from '@angular/core';
import { type IConfig } from '@onlyoffice/document-editor-angular';
import { forkJoin, of } from 'rxjs';

@Component({
  selector: 'app-onlyoffice-page',
  templateUrl: './onlyoffice-page.component.html',
  standalone: false,
  styleUrl: './onlyoffice-page.component.scss'
})
export class OnlyOfficePageComponent implements OnInit {
  // URLs fijas de desarrollo para frontend y Document Server.
  protected readonly apiBaseUrl = 'http://localhost:5020';
  protected readonly documentServerUrl = 'http://localhost:8083';
  protected readonly apiUser = 'angular-ui';

  protected config: IConfig | null = null;
  protected documents: DocumentSummary[] = [];
  protected versions: DocumentVersion[] = [];
  protected history: DocumentHistoryEntry[] = [];
  protected selectedDocument: DocumentSummary | null = null;
  protected isLoading = false;
  protected isCatalogLoading = true;
  protected isMetadataLoading = false;
  protected isUploadingDocument = false;
  protected isUploadingVersion = false;
  protected isSaving = false;
  protected loadError = '';
  protected catalogError = '';
  protected actionError = '';
  protected actionMessage = '';
  protected runtimeError = '';
  protected editorReady = false;

  constructor(private readonly http: HttpClient) {}

  ngOnInit(): void {
    this.refreshCatalog();
  }

  protected get activeDocuments(): DocumentSummary[] {
    return this.documents.filter((document) => !document.isDeleted);
  }

  protected get deletedDocuments(): DocumentSummary[] {
    return this.documents.filter((document) => document.isDeleted);
  }

  protected get selectedDocumentId(): string {
    return this.selectedDocument?.id ?? 'Sin seleccion';
  }

  protected get selectedDocumentVersion(): number | null {
    return this.selectedDocument?.currentVersionNumber ?? null;
  }

  protected get hasEditor(): boolean {
    return !!this.selectedDocument && !this.selectedDocument.isDeleted;
  }

  protected readonly onDocumentReady = (): void => {
    this.editorReady = true;
    this.runtimeError = '';
  };

  // Cuando ONLYOFFICE indica que el documento ha quedado sincronizado, refrescamos catalogo e historial.
  protected readonly onDocumentStateChange = (event: { data?: boolean }): void => {
    if (event.data === false) {
      this.isSaving = false;
      this.actionMessage = 'Los cambios del editor ya se han sincronizado con el backend.';
      this.refreshCatalog(this.selectedDocument?.id);
    }
  };

  protected readonly onLoadComponentError = (errorCode: number, errorDescription: string): void => {
    this.loadError = `No se pudo cargar el componente de ONLYOFFICE (${errorCode}): ${errorDescription}`;
    this.isLoading = false;
  };

  protected readonly onEditorError = (event: { data?: { errorDescription?: string } }): void => {
    this.runtimeError = event.data?.errorDescription ?? 'ONLYOFFICE devolvio un error en tiempo de ejecucion.';
  };

  // Carga el catalogo completo y mantiene o reajusta la seleccion actual.
  protected refreshCatalog(preferredDocumentId?: string): void {
    this.isCatalogLoading = true;
    this.catalogError = '';

    this.http
      .get<DocumentSummary[]>(`${this.apiBaseUrl}/api/v1/documents?includeDeleted=true`)
      .subscribe({
        next: (documents) => {
          this.documents = documents;
          this.isCatalogLoading = false;
          this.syncSelection(preferredDocumentId);
        },
        error: () => {
          this.isCatalogLoading = false;
          this.catalogError = 'No se pudo cargar el catalogo de documentos del backend.';
        }
      });
  }

  protected selectDocument(document: DocumentSummary): void {
    this.selectedDocument = document;
    this.loadSelectedDocumentData();
  }

  protected reloadSelection(): void {
    if (!this.selectedDocument) {
      this.refreshCatalog();
      return;
    }

    this.loadSelectedDocumentData();
  }

  // Crea un documento nuevo desde la semilla demo.docx.
  protected createNewDocument(): void {
    const proposedName = globalThis.prompt('Nombre del nuevo fichero', 'nuevo-documento.docx')?.trim();
    if (!proposedName) {
      return;
    }

    this.actionError = '';
    this.actionMessage = '';
    this.http
      .post<DocumentDetails>(`${this.apiBaseUrl}/api/v1/documents`, { name: proposedName, user: this.apiUser })
      .subscribe({
        next: (document) => {
          this.actionMessage = `Se ha creado ${document.name}.`;
          this.refreshCatalog(document.id);
        },
        error: () => {
          this.actionError = 'No se pudo crear el nuevo fichero.';
        }
      });
  }

  // Fuerza el guardado desde el editor con serviceCommand('forcesave').
  protected saveSelectedDocument(): void {
    if (!this.selectedDocument || this.selectedDocument.isDeleted) {
      return;
    }

    const editor = this.getEditorInstance();
    if (!editor) {
      this.actionError = 'El editor no esta listo para guardar.';
      return;
    }

    this.actionError = '';
    this.actionMessage = 'Solicitando guardado al editor...';
    this.isSaving = true;
    editor.serviceCommand('forcesave', true);
  }

  // Llama al endpoint de duplicado para implementar Guardar como.
  protected saveSelectedDocumentAs(): void {
    if (!this.selectedDocument || this.selectedDocument.isDeleted) {
      return;
    }

    const defaultName = this.buildCopyName(this.selectedDocument.name);
    const proposedName = globalThis.prompt('Nombre para Guardar como', defaultName)?.trim();
    if (!proposedName) {
      return;
    }

    this.actionError = '';
    this.actionMessage = '';
    this.http
      .post<DocumentDetails>(`${this.apiBaseUrl}/api/v1/documents/${this.selectedDocument.id}/duplicate`, { name: proposedName, user: this.apiUser })
      .subscribe({
        next: (document) => {
          this.actionMessage = `Se ha creado la copia ${document.name}.`;
          this.refreshCatalog(document.id);
        },
        error: () => {
          this.actionError = 'No se pudo completar Guardar como.';
        }
      });
  }

  protected deleteSelectedDocument(): void {
    if (!this.selectedDocument || this.selectedDocument.isDeleted) {
      return;
    }

    this.actionError = '';
    this.http
      .delete(`${this.apiBaseUrl}/api/v1/documents/${this.selectedDocument.id}?user=${encodeURIComponent(this.apiUser)}`)
      .subscribe({
        next: () => this.refreshCatalog(this.selectedDocument?.id),
        error: () => {
          this.actionError = 'No se pudo mover el documento a la papelera.';
        }
      });
  }

  protected restoreSelectedDocument(): void {
    if (!this.selectedDocument?.isDeleted) {
      return;
    }

    this.actionError = '';
    this.http
      .post(`${this.apiBaseUrl}/api/v1/documents/${this.selectedDocument.id}/restore`, { user: this.apiUser })
      .subscribe({
        next: () => this.refreshCatalog(this.selectedDocument?.id),
        error: () => {
          this.actionError = 'No se pudo restaurar el documento desde la papelera.';
        }
      });
  }

  protected restoreVersion(versionNumber: number): void {
    if (!this.selectedDocument) {
      return;
    }

    this.actionError = '';
    this.http
      .post(`${this.apiBaseUrl}/api/v1/documents/${this.selectedDocument.id}/versions/${versionNumber}/restore`, { user: this.apiUser })
      .subscribe({
        next: () => this.refreshCatalog(this.selectedDocument?.id),
        error: () => {
          this.actionError = 'No se pudo restaurar la version seleccionada.';
        }
      });
  }

  protected uploadDocument(fileInput: HTMLInputElement): void {
    const file = fileInput.files?.item(0);
    if (!file) {
      this.actionError = 'Selecciona un archivo antes de subirlo.';
      return;
    }

    this.isUploadingDocument = true;
    this.actionError = '';
    this.actionMessage = '';

    const formData = new FormData();
    formData.append('file', file, file.name);
    formData.append('user', this.apiUser);

    this.http
      .post<DocumentDetails>(`${this.apiBaseUrl}/api/v1/documents/upload`, formData)
      .subscribe({
        next: (document) => {
          this.isUploadingDocument = false;
          fileInput.value = '';
          this.refreshCatalog(document.id);
        },
        error: () => {
          this.isUploadingDocument = false;
          this.actionError = 'No se pudo subir el documento al backend.';
        }
      });
  }

  protected uploadVersion(fileInput: HTMLInputElement): void {
    const file = fileInput.files?.item(0);
    if (!file || !this.selectedDocument || this.selectedDocument.isDeleted) {
      this.actionError = 'Selecciona un documento activo y el archivo de la nueva version.';
      return;
    }

    this.isUploadingVersion = true;
    this.actionError = '';
    this.actionMessage = '';

    const formData = new FormData();
    formData.append('file', file, file.name);
    formData.append('user', this.apiUser);

    this.http
      .post<DocumentVersion>(`${this.apiBaseUrl}/api/v1/documents/${this.selectedDocument.id}/versions/upload`, formData)
      .subscribe({
        next: () => {
          this.isUploadingVersion = false;
          fileInput.value = '';
          this.refreshCatalog(this.selectedDocument?.id ?? undefined);
        },
        error: () => {
          this.isUploadingVersion = false;
          this.actionError = 'No se pudo subir la nueva version del documento.';
        }
      });
  }

  protected trackByDocument(_: number, document: DocumentSummary): string {
    return document.id;
  }

  protected trackByVersion(_: number, version: DocumentVersion): number {
    return version.versionNumber;
  }

  protected trackByHistory(_: number, entry: DocumentHistoryEntry): string {
    return entry.id;
  }

  private syncSelection(preferredDocumentId?: string): void {
    const selectedId = preferredDocumentId ?? this.selectedDocument?.id;
    const preferredSelection = selectedId
      ? this.documents.find((document) => document.id === selectedId) ?? null
      : null;
    const nextSelection = preferredSelection
      ?? this.activeDocuments[0]
      ?? this.deletedDocuments[0]
      ?? null;

    this.selectedDocument = nextSelection;

    if (!nextSelection) {
      this.config = null;
      this.versions = [];
      this.history = [];
      this.isLoading = false;
      this.editorReady = false;
      return;
    }

    this.loadSelectedDocumentData();
  }

  // Reune config, versiones e historial de la seleccion actual.
  private loadSelectedDocumentData(): void {
    if (!this.selectedDocument) {
      return;
    }

    const selectedDocumentId = this.selectedDocument.id;

    this.isMetadataLoading = true;
    this.isLoading = !this.selectedDocument.isDeleted;
    this.editorReady = false;
    this.loadError = '';
    this.runtimeError = '';
    this.actionError = '';
    this.actionMessage = '';
    this.config = null;

    forkJoin({
      versions: this.http.get<DocumentVersion[]>(`${this.apiBaseUrl}/api/v1/documents/${selectedDocumentId}/versions`),
      history: this.http.get<DocumentHistoryEntry[]>(`${this.apiBaseUrl}/api/v1/documents/${selectedDocumentId}/history`),
      config: this.selectedDocument.isDeleted
        ? of<IConfig | null>(null)
        : this.http.get<IConfig>(`${this.apiBaseUrl}/api/v1/onlyoffice/config/${selectedDocumentId}`)
    })
      .subscribe({
        next: ({ versions, history, config }) => {
          if (this.selectedDocument?.id !== selectedDocumentId) {
            return;
          }

          this.versions = versions;
          this.history = history;
          this.config = config ? this.decorateConfig(config) : null;
          this.isMetadataLoading = false;
          this.isLoading = false;
        },
        error: () => {
          if (this.selectedDocument?.id !== selectedDocumentId) {
            return;
          }

          this.config = null;
          this.versions = [];
          this.history = [];
          this.isMetadataLoading = false;
          this.isLoading = false;
          this.loadError = 'No se pudo obtener la informacion del documento desde el backend.';
        }
      });
  }

  // Enriquecemos la config para habilitar permisos y comandos del editor.
  private decorateConfig(config: IConfig): IConfig {
    if (!config.document) {
      return config;
    }

    const decoratedConfig: IConfig = {
      ...config,
      document: {
        fileType: config.document.fileType,
        key: config.document.key,
        title: config.document.title,
        url: config.document.url,
        info: config.document.info,
        referenceData: config.document.referenceData,
        permissions: {
          ...config.document?.permissions,
          copy: true,
          download: true,
          edit: true,
          print: true,
          review: true
        }
      },
      editorConfig: {
        ...config.editorConfig,
        createUrl: '/onlyoffice',
        customization: {
          ...config.editorConfig?.customization,
          autosave: true,
          forcesave: true
        }
      },
      events: {
        ...config.events,
        onRequestCreateNew: () => this.createNewDocument(),
        onRequestSaveAs: () => this.saveSelectedDocumentAs()
      }
    };

    return decoratedConfig;
  }

  // El wrapper deja la instancia viva en DocEditor.instances; de ahi sale el forcesave.
  private getEditorInstance(): OnlyOfficeEditorInstance | null {
    const editorId = `docxEditor-${this.selectedDocumentId}`;
    return (globalThis as { DocEditor?: { instances?: Record<string, OnlyOfficeEditorInstance | undefined> } }).DocEditor?.instances?.[editorId] ?? null;
  }

  private buildCopyName(fileName: string): string {
    const dotIndex = fileName.lastIndexOf('.');
    if (dotIndex <= 0) {
      return `${fileName}-copia`;
    }

    return `${fileName.slice(0, dotIndex)}-copia${fileName.slice(dotIndex)}`;
  }
}

interface DocumentSummary {
  id: string;
  name: string;
  currentVersionNumber: number;
  isDeleted: boolean;
  createdAtUtc: string;
  updatedAtUtc: string;
}

interface DocumentDetails extends DocumentSummary {
  versions: DocumentVersion[];
  history: DocumentHistoryEntry[];
}

interface DocumentVersion {
  versionNumber: number;
  fileName: string;
  sizeInBytes: number;
  source: string;
  createdBy: string;
  createdAtUtc: string;
}

interface DocumentHistoryEntry {
  id: string;
  type: string;
  versionNumber: number;
  user: string;
  details: string;
  occurredAtUtc: string;
}

interface OnlyOfficeEditorInstance {
  downloadAs(data?: unknown): void;
  serviceCommand(command: string, data?: unknown): void;
}
```

## 10. Crear frontend/src/app/onlyoffice-page.component.html

Accion: crear el fichero.

```html
<main class="shell">
  <section class="hero">
    <div>
      <p class="eyebrow">ONLYOFFICE + Angular</p>
      <h1>Gestor documental con editor embebido</h1>
      <p class="lead">
        Esta pantalla trabaja sobre el catalogo JSON del backend: permite subir documentos reales, moverlos a
        papelera, consultar su historico y abrir en ONLYOFFICE la version activa.
      </p>
    </div>

    <!-- Resumen rapido del estado general de la pantalla -->
    <div class="status-grid">
      <article>
        <span>Backend</span>
        <strong>{{ apiBaseUrl }}</strong>
      </article>
      <article>
        <span>Activos</span>
        <strong>{{ activeDocuments.length }}</strong>
      </article>
      <article>
        <span>Papelera</span>
        <strong>{{ deletedDocuments.length }}</strong>
      </article>
      <article>
        <span>Estado</span>
        <strong>{{ editorReady ? 'Editor listo' : (isLoading || isCatalogLoading ? 'Cargando' : 'Pendiente') }}</strong>
      </article>
    </div>
  </section>

  <!-- Bloque centralizado de feedback -->
  <section class="alerts" *ngIf="catalogError || loadError || runtimeError || actionError || actionMessage">
    <article class="alert error" *ngIf="catalogError">
      <h2>Error de catalogo</h2>
      <p>{{ catalogError }}</p>
      <button type="button" (click)="refreshCatalog(selectedDocument?.id)">Reintentar</button>
    </article>

    <article class="alert error" *ngIf="loadError">
      <h2>Error de carga</h2>
      <p>{{ loadError }}</p>
      <button type="button" (click)="reloadSelection()">Reintentar</button>
    </article>

    <article class="alert warning" *ngIf="runtimeError">
      <h2>Error del editor</h2>
      <p>{{ runtimeError }}</p>
    </article>

    <article class="alert warning" *ngIf="actionError">
      <h2>Accion no completada</h2>
      <p>{{ actionError }}</p>
    </article>

    <article class="alert success" *ngIf="actionMessage">
      <h2>Operacion</h2>
      <p>{{ actionMessage }}</p>
    </article>
  </section>

  <section class="workspace">
    <!-- Columna izquierda: catalogo y papelera -->
    <aside class="catalog-panel">
      <header class="panel-header compact">
        <div>
          <p class="panel-label">Catalogo</p>
          <h2>Documentos</h2>
        </div>
        <button type="button" (click)="refreshCatalog(selectedDocument?.id)">Actualizar</button>
      </header>

      <article class="uploader-card">
        <div>
          <p class="panel-label">Alta de documento</p>
          <h3>Subida inicial</h3>
          <p>Crea un documento nuevo usando un archivo real en lugar de demo.docx.</p>
        </div>
        <input #newDocumentFile type="file" accept=".doc,.docx,.odt,.rtf" />
        <button type="button" (click)="uploadDocument(newDocumentFile)" [disabled]="isUploadingDocument">
          {{ isUploadingDocument ? 'Subiendo...' : 'Subir documento' }}
        </button>
      </article>

      <div class="list-group">
        <div class="list-header">
          <h3>Activos</h3>
          <span>{{ activeDocuments.length }}</span>
        </div>

        <button
          type="button"
          class="document-card"
          *ngFor="let document of activeDocuments; trackBy: trackByDocument"
          [class.selected]="document.id === selectedDocument?.id"
          (click)="selectDocument(document)">
          <strong>{{ document.name }}</strong>
          <span>Version {{ document.currentVersionNumber }}</span>
          <small>{{ document.updatedAtUtc | date:'short' }}</small>
        </button>

        <p class="empty-list" *ngIf="!isCatalogLoading && activeDocuments.length === 0">
          No hay documentos activos. Sube uno nuevo para empezar.
        </p>
      </div>

      <div class="list-group trash">
        <div class="list-header">
          <h3>Papelera</h3>
          <span>{{ deletedDocuments.length }}</span>
        </div>

        <button
          type="button"
          class="document-card deleted"
          *ngFor="let document of deletedDocuments; trackBy: trackByDocument"
          [class.selected]="document.id === selectedDocument?.id"
          (click)="selectDocument(document)">
          <strong>{{ document.name }}</strong>
          <span>Eliminado</span>
          <small>{{ document.updatedAtUtc | date:'short' }}</small>
        </button>

        <p class="empty-list" *ngIf="!isCatalogLoading && deletedDocuments.length === 0">
          La papelera esta vacia.
        </p>
      </div>
    </aside>

    <!-- Columna derecha: acciones, versiones e historial -->
    <section class="details-panel">
      <header class="panel-header compact">
        <div>
          <p class="panel-label">Seleccion</p>
          <h2>{{ selectedDocument?.name ?? 'Ningun documento seleccionado' }}</h2>
        </div>
        <div class="header-actions" *ngIf="selectedDocument">
          <button type="button" (click)="createNewDocument()">Nuevo fichero</button>
          <button type="button" (click)="saveSelectedDocument()" [disabled]="!hasEditor || isSaving">{{ isSaving ? 'Guardando...' : 'Guardar' }}</button>
          <button type="button" (click)="saveSelectedDocumentAs()" [disabled]="!hasEditor">Guardar como</button>
          <button type="button" (click)="reloadSelection()">Recargar</button>
          <button type="button" class="secondary" *ngIf="!selectedDocument.isDeleted" (click)="deleteSelectedDocument()">Enviar a papelera</button>
          <button type="button" class="secondary" *ngIf="selectedDocument.isDeleted" (click)="restoreSelectedDocument()">Restaurar</button>
        </div>
      </header>

      <div class="selection-meta" *ngIf="selectedDocument as document; else noSelection">
        <article>
          <span>Id</span>
          <strong>{{ selectedDocumentId }}</strong>
        </article>
        <article>
          <span>Version activa</span>
          <strong>{{ selectedDocumentVersion }}</strong>
        </article>
        <article>
          <span>Servidor ONLYOFFICE</span>
          <strong>{{ documentServerUrl }}</strong>
        </article>
      </div>

      <article class="uploader-card inline" *ngIf="selectedDocument && !selectedDocument.isDeleted">
        <div>
          <p class="panel-label">Nueva version</p>
          <h3>Subir revision</h3>
          <p>Genera una version adicional en el historico del documento actual.</p>
        </div>
        <input #newVersionFile type="file" accept=".doc,.docx,.odt,.rtf" />
        <button type="button" (click)="uploadVersion(newVersionFile)" [disabled]="isUploadingVersion">
          {{ isUploadingVersion ? 'Subiendo...' : 'Subir version' }}
        </button>
      </article>

      <div class="data-columns" *ngIf="selectedDocument">
        <article class="data-card">
          <div class="list-header">
            <h3>Versiones</h3>
            <span>{{ versions.length }}</span>
          </div>

          <div class="loading subtle" *ngIf="isMetadataLoading">
            <p>Cargando versiones...</p>
          </div>

          <div class="timeline-item version" *ngFor="let version of versions; trackBy: trackByVersion">
            <div>
              <strong>v{{ version.versionNumber }} · {{ version.fileName }}</strong>
              <p>{{ version.source }} · {{ version.createdBy }} · {{ version.createdAtUtc | date:'short' }}</p>
            </div>
            <button type="button" class="ghost" *ngIf="!selectedDocument.isDeleted && version.versionNumber !== selectedDocument.currentVersionNumber" (click)="restoreVersion(version.versionNumber)">
              Restaurar
            </button>
          </div>

          <p class="empty-list" *ngIf="!isMetadataLoading && versions.length === 0">
            No hay versiones registradas.
          </p>
        </article>

        <article class="data-card">
          <div class="list-header">
            <h3>Historico</h3>
            <span>{{ history.length }}</span>
          </div>

          <div class="loading subtle" *ngIf="isMetadataLoading">
            <p>Cargando historico...</p>
          </div>

          <div class="timeline-item" *ngFor="let entry of history; trackBy: trackByHistory">
            <strong>{{ entry.type }}</strong>
            <p>{{ entry.details }}</p>
            <small>v{{ entry.versionNumber }} · {{ entry.user }} · {{ entry.occurredAtUtc | date:'short' }}</small>
          </div>

          <p class="empty-list" *ngIf="!isMetadataLoading && history.length === 0">
            No hay eventos registrados.
          </p>
        </article>
      </div>
    </section>
  </section>

  <ng-template #noSelection>
    <article class="empty-state">
      <h3>Sin seleccion</h3>
      <p>Selecciona un documento del catalogo o sube uno nuevo para trabajar con ONLYOFFICE.</p>
    </article>
  </ng-template>

  <!-- Zona del editor embebido -->
  <section class="editor-panel">
    <header class="panel-header">
      <div>
        <p class="panel-label">Editor</p>
        <h2>{{ selectedDocument?.name ?? 'Sin documento activo' }}</h2>
      </div>
      <button type="button" *ngIf="selectedDocument && !selectedDocument.isDeleted" (click)="reloadSelection()">Recargar config</button>
    </header>

    <div class="loading" *ngIf="isLoading">
      <div class="pulse"></div>
      <p>Solicitando configuracion al backend...</p>
    </div>

    <article class="empty-state editor-empty" *ngIf="selectedDocument?.isDeleted && !isLoading">
      <h3>Documento en papelera</h3>
      <p>Restaura el documento para volver a abrirlo en ONLYOFFICE.</p>
    </article>

    <article class="empty-state editor-empty" *ngIf="!selectedDocument && !isLoading">
      <h3>Editor inactivo</h3>
      <p>No hay ningun documento seleccionado.</p>
    </article>

    <document-editor
      *ngIf="config && !isLoading && hasEditor"
      [id]="'docxEditor-' + selectedDocumentId"
      [documentServerUrl]="documentServerUrl"
      [config]="config"
      width="100%"
      height="720px"
      [events_onDocumentStateChange]="onDocumentStateChange"
      [events_onDocumentReady]="onDocumentReady"
      [events_onError]="onEditorError"
      [onLoadComponentError]="onLoadComponentError">
    </document-editor>
  </section>
</main>
```

## 11. Crear frontend/src/app/onlyoffice-page.component.scss

Accion: crear el fichero.

```scss
:host {
  display: block;
}

:host::before {
  content: '';
  position: fixed;
  inset: 0;
  background:
    radial-gradient(circle at top left, rgba(18, 121, 208, 0.16), transparent 34%),
    radial-gradient(circle at bottom right, rgba(230, 167, 56, 0.16), transparent 28%),
    linear-gradient(180deg, #f8fbff 0%, #eef4fb 42%, #f8f1e4 100%);
  z-index: -1;
}

/* Estilo base de botones para todas las acciones de la consola. */
button {
  border: 0;
  border-radius: 999px;
  padding: 0.85rem 1.3rem;
  font: inherit;
  font-weight: 600;
  color: #fffdf7;
  background: linear-gradient(135deg, #0d4c92 0%, #1479d0 100%);
  cursor: pointer;
  transition: transform 0.18s ease, box-shadow 0.18s ease, opacity 0.18s ease;
}

button:hover:not(:disabled) {
  transform: translateY(-1px);
  box-shadow: 0 14px 28px rgba(20, 121, 208, 0.24);
}

button:disabled {
  opacity: 0.6;
  cursor: wait;
}

button.secondary,
button.ghost,
.document-card {
  color: #12314f;
  background: #f5f8fc;
  box-shadow: none;
}

button.ghost {
  padding: 0.55rem 1rem;
  border: 1px solid rgba(13, 76, 146, 0.16);
  background: rgba(255, 255, 255, 0.82);
}

input[type='file'] {
  width: 100%;
  max-width: 100%;
}

/* Contenedor general y cabecera visual. */
.shell {
  width: min(1440px, calc(100% - 2rem));
  margin: 0 auto;
  padding: 2rem 0 3rem;
}

.hero {
  display: grid;
  gap: 1.5rem;
  grid-template-columns: 1.2fr 0.8fr;
  align-items: end;
  margin-bottom: 1.5rem;
}

.eyebrow,
.panel-label,
.status-grid span {
  margin: 0 0 0.45rem;
  font-size: 0.78rem;
  font-weight: 700;
  letter-spacing: 0.12em;
  text-transform: uppercase;
  color: #996515;
}

h1,
h2,
p {
  margin: 0;
}

h1 {
  max-width: 10ch;
  font-size: clamp(2.6rem, 5vw, 4.5rem);
  line-height: 0.95;
}

.lead {
  max-width: 60ch;
  margin-top: 1rem;
  font-size: 1.05rem;
  line-height: 1.6;
  color: #42566f;
}

.status-grid {
  display: grid;
  gap: 0.9rem;
  grid-template-columns: repeat(2, minmax(0, 1fr));
}

.status-grid article,
.editor-panel,
.alert,
.catalog-panel,
.details-panel,
.uploader-card,
.data-card,
.empty-state {
  border: 1px solid rgba(16, 35, 61, 0.08);
  border-radius: 24px;
  background: rgba(255, 255, 255, 0.78);
  backdrop-filter: blur(14px);
  box-shadow: 0 18px 45px rgba(34, 63, 109, 0.08);
}

.status-grid article {
  padding: 1rem;
}

.status-grid strong {
  display: block;
  word-break: break-word;
  font-size: 0.95rem;
}

/* Bloques de alertas y paneles principales. */
.alerts {
  display: grid;
  gap: 1rem;
  margin-bottom: 1.25rem;
}

.alert {
  padding: 1rem 1.1rem;
}

.alert h2 {
  margin-bottom: 0.4rem;
  font-size: 1rem;
}

.alert p {
  margin-bottom: 0.9rem;
  color: #42566f;
}

.alert.error {
  border-color: rgba(183, 56, 32, 0.2);
}

.alert.warning {
  border-color: rgba(153, 101, 21, 0.2);
}

.alert.success {
  border-color: rgba(20, 121, 208, 0.2);
}

.editor-panel {
  padding: 1rem;
}

.workspace {
  display: grid;
  grid-template-columns: minmax(280px, 360px) minmax(0, 1fr);
  gap: 1.25rem;
  margin-bottom: 1.25rem;
}

.catalog-panel,
.details-panel {
  padding: 1rem;
}

.catalog-panel {
  display: grid;
  align-content: start;
  gap: 1rem;
}

.panel-header.compact {
  margin-bottom: 0;
}

.header-actions {
  display: flex;
  flex-wrap: wrap;
  justify-content: flex-end;
  gap: 0.65rem;
}

.uploader-card {
  display: grid;
  gap: 0.85rem;
  padding: 1rem;
  background: linear-gradient(180deg, rgba(247, 250, 255, 0.94) 0%, rgba(255, 247, 232, 0.9) 100%);
}

.uploader-card h3,
.list-header h3,
.empty-state h3 {
  margin: 0;
  font-size: 1.05rem;
}

.uploader-card p,
.timeline-item p,
.empty-state p {
  color: #42566f;
  line-height: 1.5;
}

.uploader-card.inline {
  margin: 1rem 0 1.1rem;
}

.list-group {
  display: grid;
  gap: 0.7rem;
}

.list-group.trash {
  padding-top: 0.35rem;
  border-top: 1px solid rgba(16, 35, 61, 0.08);
}

.list-header {
  display: flex;
  justify-content: space-between;
  align-items: center;
  gap: 1rem;
}

.list-header span,
.selection-meta span,
.timeline-item small {
  color: #6a7e95;
  font-size: 0.85rem;
}

.document-card {
  display: grid;
  justify-items: start;
  gap: 0.2rem;
  padding: 1rem;
  border: 1px solid rgba(18, 49, 79, 0.1);
  border-radius: 18px;
  text-align: left;
}

.document-card strong,
.selection-meta strong,
.timeline-item strong {
  display: block;
  word-break: break-word;
}

.document-card.selected {
  border-color: rgba(20, 121, 208, 0.4);
  background: rgba(223, 238, 252, 0.96);
  box-shadow: inset 0 0 0 1px rgba(20, 121, 208, 0.14);
}

.document-card.deleted {
  background: rgba(252, 245, 236, 0.94);
}

.document-card span,
.document-card small {
  color: #42566f;
}

.details-panel {
  display: block;
  padding-bottom: 1.2rem;
}

.selection-meta {
  display: grid;
  gap: 0.9rem;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  margin-top: 1rem;
  margin-bottom: 1rem;
}

.selection-meta article {
  padding: 0.95rem 1rem;
  border-radius: 18px;
  background: rgba(244, 248, 253, 0.92);
  border: 1px solid rgba(18, 49, 79, 0.08);
}

.data-columns {
  display: grid;
  gap: 1rem;
  grid-template-columns: repeat(2, minmax(0, 1fr));
}

.data-card {
  padding: 1rem;
  display: grid;
  align-content: start;
  gap: 0.9rem;
}

.timeline-item {
  display: grid;
  gap: 0.35rem;
  padding: 0.95rem 1rem;
  border: 1px solid rgba(18, 49, 79, 0.08);
  border-radius: 18px;
  background: rgba(251, 252, 255, 0.9);
}

.timeline-item.version {
  grid-template-columns: minmax(0, 1fr) auto;
  align-items: center;
  gap: 0.8rem;
}

.empty-list {
  margin: 0;
  padding: 0.8rem 0;
  color: #6a7e95;
}

.empty-state {
  padding: 1.2rem;
}

.editor-empty {
  margin-top: 1rem;
}

.panel-header {
  display: flex;
  justify-content: space-between;
  gap: 1rem;
  align-items: center;
  margin-bottom: 1rem;
}

.panel-header h2 {
  font-size: 1.4rem;
}

/* Estado de carga del editor. */
.loading {
  display: grid;
  place-items: center;
  gap: 1rem;
  min-height: 320px;
  color: #42566f;
}

.loading.subtle {
  min-height: auto;
  place-items: start;
  padding: 0.35rem 0;
}

.pulse {
  width: 72px;
  height: 72px;
  border-radius: 50%;
  background: radial-gradient(circle, #1479d0 0%, #66b7ff 45%, rgba(102, 183, 255, 0.08) 72%);
  animation: pulse 1.6s ease-out infinite;
}

@keyframes pulse {
  0% {
    transform: scale(0.92);
    opacity: 0.8;
  }

  70% {
    transform: scale(1.08);
    opacity: 1;
  }

  100% {
    transform: scale(0.92);
    opacity: 0.8;
  }
}

@media (max-width: 900px) {
  .hero {
    grid-template-columns: 1fr;
  }

  .workspace,
  .data-columns,
  .selection-meta {
    grid-template-columns: 1fr;
  }
}

@media (max-width: 640px) {
  .shell {
    width: min(100% - 1rem, 1200px);
    padding-top: 1rem;
  }

  .status-grid {
    grid-template-columns: 1fr;
  }

  .panel-header {
    flex-direction: column;
    align-items: flex-start;
  }

  .timeline-item.version,
  .header-actions {
    grid-template-columns: 1fr;
  }

  button {
    width: 100%;
  }
}
```

## 12. Crear backend/src/API/App_Data/demo.docx

Accion: crear la carpeta backend/src/API/App_Data y copiar dentro un .docx valido con el nombre demo.docx.

No se incluye en texto porque es binario.

## Comandos finales

### Docker ONLYOFFICE

```powershell
docker rm -f onlyoffice-documentserver
docker run -d --name onlyoffice-documentserver -p 8083:80 -e JWT_ENABLED=true -e JWT_SECRET=onlyoffice-secret-key onlyoffice/documentserver
```

### Backend

```powershell
Set-Location backend
dotnet restore FormaOnly.sln
dotnet run --project src/API/FormaOnly.API.csproj --urls http://localhost:5020
```

### Frontend

```powershell
Set-Location frontend
npm install
npm start -- --host 127.0.0.1 --port 4201
```

### URL de trabajo

```text
http://127.0.0.1:4201/onlyoffice
```
