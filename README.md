# FormaOnly - OnlyOffice Backend

Este repositorio queda preparado en esta fase para integrar ONLYOFFICE Docs desde el backend .NET 8 antes de conectar el frontend Angular.

## Objetivo de esta fase

- Exponer endpoints backend para abrir un documento en ONLYOFFICE.
- Servir un archivo .docx de prueba desde el API.
- Recibir el callback de ONLYOFFICE cuando el documento se guarda.
- Persistir una copia guardada y aumentar la version del documento para evitar problemas de cache.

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
  }
}
```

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

```json
"OnlyOffice": {
  "FrontendBaseUrl": "http://localhost:4200",
  "BackendPublicBaseUrl": "http://host.docker.internal:5020",
  "DocumentServerInternalUrl": "http://localhost:8083",
  "JwtEnabled": false,
  "JwtSecret": ""
}
```

### Explicacion de cada valor

- FrontendBaseUrl: URL esperada del frontend Angular en desarrollo.
- BackendPublicBaseUrl: URL que debe usar el contenedor de ONLYOFFICE para alcanzar el host Windows. No debe usarse localhost aqui.
- DocumentServerInternalUrl: URL del servidor ONLYOFFICE levantado localmente.
- JwtEnabled y JwtSecret: preparados para una fase posterior. En esta fase JWT queda desactivado.

## Cambios de codigo realizados

### Archivos creados

- backend/src/API/Controllers/OnlyOfficeController.cs
- backend/src/API/App_Data/demo.docx
- README.md
- .gitignore

### Archivos modificados

- backend/src/API/Program.cs
- backend/src/API/appsettings.Development.json

## Explicacion del codigo

### Program.cs

Archivo: backend/src/API/Program.cs

Cambios:

- Se registro AddHttpClient para que el backend pueda descargar el archivo final desde la URL devuelta por ONLYOFFICE en el callback.
- Se mantiene CORS abierto para `http://localhost:4200` en esta fase local.
- No se activo UseHttpsRedirection para evitar conflictos innecesarios entre Docker, host y URLs locales durante la primera integracion.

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

Esto esta pensado como un primer paso funcional. En una siguiente fase, el almacenamiento y versionado deberian moverse a Application/Infrastructure y persistirse fuera de memoria.

## Validaciones ejecutadas

Se verifico lo siguiente:

- El proyecto API compila con dotnet build.
- El API arranca en `http://localhost:5020`.
- GET /api/v1/health responde correctamente.
- GET /api/v1/onlyoffice/config/{id} devuelve URLs con host.docker.internal.
- GET /api/v1/onlyoffice/files/{id} devuelve un .docx valido.
- POST /api/v1/onlyoffice/callback/{id} devuelve { "error": 0 }.
- Tras el callback se crea backend/src/API/App_Data/{documentId}.docx.
- Tras el callback la key del documento sube de v1 a v2.

## Punto critico de red

En local, ONLYOFFICE corre dentro de Docker. Por eso:

- Angular puede hablar con `http://localhost:5020`.
- El contenedor de ONLYOFFICE no debe usar `http://localhost:5020`.
- El contenedor debe usar `http://host.docker.internal:5020`.

Si se usa localhost en document.url o callbackUrl, el editor suele abrir mal o no guardar.

## Proximo paso recomendado

El siguiente paso es crear una rama dedicada para el frontend e integrar:

- @onlyoffice/document-editor-angular
- HttpClientModule
- carga de config desde GET /api/v1/onlyoffice/config/{documentId}
- render del editor con documentServerUrl apuntando a `http://localhost:8083`
