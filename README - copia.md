# FormaOnly - Integracion local con OnlyOffice

Este repositorio queda preparado en esta fase para integrar ONLYOFFICE Docs con backend .NET 8 y frontend Angular, incluyendo carga real del editor en una ruta dedicada.

## Objetivo de esta fase

- Exponer endpoints backend para abrir un documento en ONLYOFFICE.
- Servir un archivo .docx de prueba desde el API.
- Recibir el callback de ONLYOFFICE cuando el documento se guarda.
- Persistir una copia guardada y aumentar la version del documento para evitar problemas de cache.
- Firmar la configuracion con JWT para que el Document Server cargue el editor sin rechazar el payload.
- Montar el editor en Angular en una pagina propia: /onlyoffice.

## Endpoints implementados

Controlador: backend/src/API/Controllers/OnlyOfficeController.cs

- GET /api/v1/onlyoffice/config/{documentId}
- GET /api/v1/onlyoffice/files/{documentId}
- POST /api/v1/onlyoffice/callback/{documentId}

### GET /config/{documentId}

Devuelve la configuracion que consumira el frontend Angular con el wrapper de ONLYOFFICE.

Campos importantes:

- document.url: URL del archivo que abrira ONLYOFFICE.
- editorConfig.callbackUrl: URL a la que ONLYOFFICE notificara los guardados.
- document.key: version del documento. Se incrementa tras un guardado correcto.

Ejemplo de respuesta:

```json
{
  "document": {
    "fileType": "docx",
    "key": "doc-11111111-1111-1111-1111-111111111111-v1",
    "title": "demo.docx",
    "url": "http://host.docker.internal:5020/api/v1/onlyoffice/files/11111111-1111-1111-1111-111111111111"
  },
  "documentType": "word",
  "editorConfig": {
    "callbackUrl": "http://host.docker.internal:5020/api/v1/onlyoffice/callback/11111111-1111-1111-1111-111111111111",
    "mode": "edit",
    "user": {
      "id": "1",
      "name": "Administrador"
    }
  },
  "token": "<jwt-firmado>"
}
```

Cuando JWT esta habilitado en el contenedor de ONLYOFFICE, este campo token debe contener la firma del payload completo que se envia al editor.

### GET /files/{documentId}

Sirve el archivo .docx. Si no existe una copia persistida para ese documentId, usa el archivo semilla:

- backend/src/API/App_Data/demo.docx

Si ya existe una copia guardada, devuelve:

- backend/src/API/App_Data/{documentId}.docx

### POST /callback/{documentId}

Procesa callbacks de ONLYOFFICE. En esta fase se atienden al menos los estados 2 y 6.

Comportamiento:

- Lee la URL que manda ONLYOFFICE en el payload.
- Descarga el archivo generado.
- Lo guarda en backend/src/API/App_Data/{documentId}.docx.
- Incrementa la version en memoria para que el siguiente config entregue una key nueva.
- Devuelve { "error": 0 }.

## Configuracion de desarrollo

Archivo: backend/src/API/appsettings.Development.json

Se ha añadido la seccion OnlyOffice:

Fichero: backend/src/API/appsettings.Development.json

```json
"OnlyOffice": {
  "FrontendBaseUrl": "http://localhost:4200",
  "BackendPublicBaseUrl": "http://host.docker.internal:5020",
  "DocumentServerInternalUrl": "http://localhost:8083",
  "JwtEnabled": true,
  "JwtSecret": "onlyoffice-secret-key"
}
```

Codigo actual del archivo:

Fichero: backend/src/API/appsettings.Development.json

```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "OnlyOffice": {
    "FrontendBaseUrl": "http://localhost:4200",
    "BackendPublicBaseUrl": "http://host.docker.internal:5020",
    "DocumentServerInternalUrl": "http://localhost:8083",
    "JwtEnabled": true,
    "JwtSecret": "onlyoffice-secret-key"
  }
}
```

### Explicacion de cada valor

- FrontendBaseUrl: URL esperada del frontend Angular en desarrollo.
- BackendPublicBaseUrl: URL que debe usar el contenedor de ONLYOFFICE para alcanzar el host Windows. No debe usarse localhost aqui.
- DocumentServerInternalUrl: URL del servidor ONLYOFFICE levantado localmente.
- JwtEnabled: indica si el backend debe firmar la configuracion del editor.
- JwtSecret: secreto compartido con el contenedor de ONLYOFFICE. En este entorno local coincide con onlyoffice-secret-key.

### Nota importante sobre JWT

En este entorno el contenedor ONLYOFFICE tiene JWT activado. Por eso el backend ahora firma la configuracion del editor y devuelve el campo token.

Ademas, la firma se genera manualmente con HMAC SHA-256 en lugar de usar la emision JWT estandar de .NET, porque la libreria de Microsoft rechaza este secreto concreto por longitud minima, mientras que ONLYOFFICE si lo acepta y lo valida correctamente.

## Cambios de codigo realizados

### Archivos creados

- backend/src/API/Controllers/OnlyOfficeController.cs
- backend/src/API/App_Data/demo.docx
- README.md
- .gitignore

### Archivos modificados

- backend/src/API/Program.cs
- backend/src/API/appsettings.Development.json
- frontend/package.json
- frontend/src/app/app-routing.module.ts
- frontend/src/app/app.module.ts
- frontend/src/app/app.component.html
- frontend/src/app/app.component.scss
- frontend/src/app/app.component.ts
- frontend/src/app/home.component.html
- frontend/src/app/home.component.scss
- frontend/src/app/home.component.ts
- frontend/src/app/onlyoffice-page.component.html
- frontend/src/app/onlyoffice-page.component.scss
- frontend/src/app/onlyoffice-page.component.ts

## Explicacion del codigo

### Program.cs

Archivo: backend/src/API/Program.cs

Cambios:

- Se registro AddHttpClient para que el backend pueda descargar el archivo final desde la URL devuelta por ONLYOFFICE en el callback.
- Se amplio CORS para localhost y 127.0.0.1 en puertos 4200 y 4201, que fueron los orígenes reales usados durante la integracion Angular.
- No se activo UseHttpsRedirection para evitar conflictos innecesarios entre Docker, host y URLs locales durante la primera integracion.

Codigo actual del archivo:

Fichero: backend/src/API/Program.cs

```csharp
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddHttpClient();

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
app.Run();
```

### OnlyOfficeController.cs

Archivo: backend/src/API/Controllers/OnlyOfficeController.cs

Responsabilidades del controlador:

- Construir la configuracion del editor.
- Servir el archivo fuente.
- Recibir y procesar callbacks de guardado.

Decisiones actuales:

- El versionado del documento se guarda en memoria con un Dictionary<Guid, int>.
- El almacenamiento es local en App_Data.
- El archivo inicial de prueba es demo.docx.
- Si JwtEnabled esta activo, el backend firma el payload completo y lo devuelve como token.
- La firma se genera con HMAC SHA-256 compatible con la configuracion real del contenedor ONLYOFFICE.

Esto esta pensado como un primer paso funcional. En una siguiente fase, el almacenamiento y versionado deberian moverse a Application/Infrastructure y persistirse fuera de memoria.

Codigo actual del archivo:

Fichero: backend/src/API/Controllers/OnlyOfficeController.cs

```csharp
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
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

    if (IsJwtEnabled())
    {
      config.Token = GenerateToken(config);
    }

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

  private bool IsJwtEnabled()
  {
    return bool.TryParse(_configuration["OnlyOffice:JwtEnabled"], out var enabled) && enabled;
  }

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
          { "url", config.Document.Url }
        }
      },
      { "documentType", config.DocumentType },
      { "editorConfig", new Dictionary<string, object>
        {
          { "callbackUrl", config.EditorConfig.CallbackUrl },
          { "mode", config.EditorConfig.Mode },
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
```

## Validaciones ejecutadas

Se verifico lo siguiente:

- El proyecto API compila con dotnet build.
- El API arranca en `http://localhost:5020`.
- El frontend Angular arranca en `http://127.0.0.1:4201`.
- GET /api/v1/health responde correctamente.
- GET /api/v1/onlyoffice/config/{id} devuelve URLs con host.docker.internal.
- GET /api/v1/onlyoffice/config/{id} devuelve tambien el campo token cuando JwtEnabled esta activo.
- GET /api/v1/onlyoffice/files/{id} devuelve un .docx valido.
- POST /api/v1/onlyoffice/callback/{id} devuelve { "error": 0 }.
- Tras el callback se crea backend/src/API/App_Data/{documentId}.docx.
- Tras el callback la key del documento sube de v1 a v2.
- La ruta Angular /onlyoffice carga el iframe del editor sin el error "The document security token is not correctly formed".
- El editor termina en estado "Editor listo".

## Frontend Angular conectado

La integracion del editor ya no vive en la pagina principal. Se monto en una ruta dedicada:

- /onlyoffice

La pagina Angular hace lo siguiente:

- Llama a GET /api/v1/onlyoffice/config/{documentId}.
- Pasa la configuracion recibida directamente al wrapper @onlyoffice/document-editor-angular.
- Muestra estados de carga, error y editor listo.

Puntos relevantes del frontend:

- apiBaseUrl: http://localhost:5020
- documentServerUrl: http://localhost:8083
- documentId de prueba: 11111111-1111-1111-1111-111111111111

La ruta se declaro en frontend/src/app/app-routing.module.ts y la pagina del editor se implemento en frontend/src/app/onlyoffice-page.component.ts.

### AppModule

Archivo: frontend/src/app/app.module.ts

Responsabilidad:

- Declarar HomeComponent y OnlyOfficePageComponent.
- Importar DocumentEditorModule para usar el wrapper oficial de ONLYOFFICE.
- Registrar provideHttpClient para cargar la configuracion desde el backend.

Codigo actual del archivo:

Fichero: frontend/src/app/app.module.ts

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
    DocumentEditorModule,
    AppRoutingModule
  ],
  providers: [provideHttpClient()],
  bootstrap: [AppComponent]
})
export class AppModule { }
```

### AppRoutingModule

Archivo: frontend/src/app/app-routing.module.ts

Responsabilidad:

- Mantener la home separada de la pantalla del editor.
- Exponer la ruta /onlyoffice para la integracion real.

Codigo actual del archivo:

Fichero: frontend/src/app/app-routing.module.ts

```ts
import { NgModule } from '@angular/core';
import { RouterModule, Routes } from '@angular/router';
import { HomeComponent } from './home.component';
import { OnlyOfficePageComponent } from './onlyoffice-page.component';

const routes: Routes = [
  { path: '', component: HomeComponent },
  { path: 'onlyoffice', component: OnlyOfficePageComponent },
  { path: '**', redirectTo: '' }
];

@NgModule({
  imports: [RouterModule.forRoot(routes)],
  exports: [RouterModule]
})
export class AppRoutingModule { }
```

### OnlyOfficePageComponent

Archivo: frontend/src/app/onlyoffice-page.component.ts

Responsabilidades del componente:

- Solicitar la configuracion del documento al backend.
- Renderizar el wrapper document-editor con la config recibida.
- Exponer estados de carga, error y editor listo para diagnostico rapido.

Decisiones actuales:

- El documentId esta fijo para la prueba local.
- El backend se consume por http://localhost:5020.
- El Document Server se consume por http://localhost:8083.
- La configuracion se recarga manualmente con el boton Recargar config.

Codigo actual del archivo:

Fichero: frontend/src/app/onlyoffice-page.component.ts

```ts
import { HttpClient } from '@angular/common/http';
import { Component, OnInit } from '@angular/core';
import { type IConfig } from '@onlyoffice/document-editor-angular';

@Component({
  selector: 'app-onlyoffice-page',
  templateUrl: './onlyoffice-page.component.html',
  standalone: false,
  styleUrl: './onlyoffice-page.component.scss'
})
export class OnlyOfficePageComponent implements OnInit {
  protected readonly apiBaseUrl = 'http://localhost:5020';
  protected readonly documentServerUrl = 'http://localhost:8083';
  protected readonly documentId = '11111111-1111-1111-1111-111111111111';

  protected config: IConfig | null = null;
  protected isLoading = true;
  protected loadError = '';
  protected runtimeError = '';
  protected editorReady = false;

  constructor(private readonly http: HttpClient) {}

  ngOnInit(): void {
    this.loadConfig();
  }

  protected readonly onDocumentReady = (): void => {
    this.editorReady = true;
    this.runtimeError = '';
  };

  protected readonly onLoadComponentError = (errorCode: number, errorDescription: string): void => {
    this.loadError = `No se pudo cargar el componente de ONLYOFFICE (${errorCode}): ${errorDescription}`;
    this.isLoading = false;
  };

  protected readonly onEditorError = (event: { data?: { errorDescription?: string } }): void => {
    this.runtimeError = event.data?.errorDescription ?? 'ONLYOFFICE devolvio un error en tiempo de ejecucion.';
  };

  protected reloadConfig(): void {
    this.loadConfig();
  }

  private loadConfig(): void {
    this.isLoading = true;
    this.editorReady = false;
    this.loadError = '';
    this.runtimeError = '';

    this.http
      .get<IConfig>(`${this.apiBaseUrl}/api/v1/onlyoffice/config/${this.documentId}`)
      .subscribe({
        next: (config) => {
          this.config = config;
          this.isLoading = false;
        },
        error: () => {
          this.config = null;
          this.isLoading = false;
          this.loadError = 'No se pudo obtener la configuracion del editor desde el backend.';
        }
      });
  }
}
```

### Template del editor

Archivo: frontend/src/app/onlyoffice-page.component.html

Responsabilidad:

- Mostrar el contexto tecnico de la integracion.
- Pintar errores de carga y runtime.
- Montar el editor solo cuando la configuracion ya esta cargada.

Codigo actual del archivo:

Fichero: frontend/src/app/onlyoffice-page.component.html

```html
<main class="shell">
  <section class="hero">
    <div>
      <p class="eyebrow">ONLYOFFICE + Angular</p>
      <h1>Editor conectado al backend local</h1>
      <p class="lead">
        Esta pantalla carga la configuracion del documento desde el API .NET y monta el editor usando el
        servidor ONLYOFFICE de Docker en localhost:8083.
      </p>
    </div>

    <div class="status-grid">
      <article>
        <span>Backend</span>
        <strong>{{ apiBaseUrl }}</strong>
      </article>
      <article>
        <span>Document Server</span>
        <strong>{{ documentServerUrl }}</strong>
      </article>
      <article>
        <span>Documento</span>
        <strong>{{ documentId }}</strong>
      </article>
      <article>
        <span>Estado</span>
        <strong>{{ editorReady ? 'Editor listo' : (isLoading ? 'Cargando' : 'Pendiente') }}</strong>
      </article>
    </div>
  </section>

  <section class="alerts" *ngIf="loadError || runtimeError">
    <article class="alert error" *ngIf="loadError">
      <h2>Error de carga</h2>
      <p>{{ loadError }}</p>
      <button type="button" (click)="reloadConfig()">Reintentar</button>
    </article>

    <article class="alert warning" *ngIf="runtimeError">
      <h2>Error del editor</h2>
      <p>{{ runtimeError }}</p>
    </article>
  </section>

  <section class="editor-panel">
    <header class="panel-header">
      <div>
        <p class="panel-label">Vista de integracion</p>
        <h2>Documento de prueba</h2>
      </div>
      <button type="button" (click)="reloadConfig()">Recargar config</button>
    </header>

    <div class="loading" *ngIf="isLoading">
      <div class="pulse"></div>
      <p>Solicitando configuracion al backend...</p>
    </div>

    <document-editor
      *ngIf="config && !isLoading"
      id="docxEditor"
      [documentServerUrl]="documentServerUrl"
      [config]="config"
      width="100%"
      height="720px"
      [events_onDocumentReady]="onDocumentReady"
      [events_onError]="onEditorError"
      [onLoadComponentError]="onLoadComponentError">
    </document-editor>
  </section>
</main>
```

### Estilos de la pagina del editor

Archivo: frontend/src/app/onlyoffice-page.component.scss

Responsabilidad:

- Dar una pantalla dedicada al editor con cabecera, métricas y estados visibles.
- Mantener el layout usable en desktop y mobile.

Codigo actual del archivo:

Fichero: frontend/src/app/onlyoffice-page.component.scss

```scss
:host {
	display: block;
}

button {
	border: 0;
	border-radius: 999px;
	padding: 0.85rem 1.3rem;
	font: inherit;
	font-weight: 600;
	color: #fffdf7;
	background: linear-gradient(135deg, #0d4c92 0%, #1479d0 100%);
	cursor: pointer;
}

.shell {
	width: min(1200px, calc(100% - 2rem));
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
.alert {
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

.editor-panel {
	padding: 1rem;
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

.loading {
	display: grid;
	place-items: center;
	gap: 1rem;
	min-height: 320px;
	color: #42566f;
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

	button {
		width: 100%;
	}
}
```

## Punto critico de red

En local, ONLYOFFICE corre dentro de Docker. Por eso:

- Angular puede hablar con `http://localhost:5020`.
- El contenedor de ONLYOFFICE no debe usar `http://localhost:5020`.
- El contenedor debe usar `http://host.docker.internal:5020`.

Si se usa localhost en document.url o callbackUrl, el editor suele abrir mal o no guardar.

## Proximo paso recomendado

El siguiente paso recomendado es cerrar la parte de endurecimiento de la integracion:

- Validar tambien JWT en el endpoint POST /api/v1/onlyoffice/callback/{documentId}.
- Sustituir el almacenamiento en memoria y App_Data por persistencia real en Application/Infrastructure.
- Cambiar el documentId fijo por un flujo real desde backend y frontend.
