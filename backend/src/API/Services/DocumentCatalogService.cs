using System.Text.Json;

namespace FormaOnly.API.Services;

public sealed class DocumentCatalogService
{
    private const string SystemUser = "system";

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

    public DocumentDetails CreateDocument(string? name = null, string? user = null)
    {
        return EnsureDocument(Guid.NewGuid(), name, user);
    }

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