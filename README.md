# FormaOnly - ONLYOFFICE local con .NET 8 y Angular

Este repositorio queda documentado en una sola version funcional: backend .NET 8, frontend Angular 19 y ONLYOFFICE Docs en Docker, con catalogo JSON, versionado en disco, papelera, historico, subida real de archivos, guardado, guardar como y nuevo fichero desde la UI.

Si lo que necesitas es replicarlo partiendo de un proyecto nuevo de .NET y Angular, sigue la guia detallada en docs/proyecto-nuevo-onlyoffice.md.

## Estado actual

La integracion documentada en este README ya cubre:

- Editor ONLYOFFICE embebido en la ruta /onlyoffice.
- Backend con configuracion firmada por JWT para ONLYOFFICE.
- Catalogo de documentos persistido en JSON.
- Versiones por documento almacenadas en disco.
- Historico de eventos por documento.
- Papelera logica y restauracion.
- Subida real de documentos.
- Subida de nuevas versiones.
- Nuevo fichero, guardar y guardar como desde Angular.

## Arquitectura

- Backend: .NET 8 Web API en backend/src/API.
- Frontend: Angular 19 basado en modulos en frontend.
- Document Server: ONLYOFFICE Docs en Docker.
- Persistencia documental local:
  - backend/src/API/App_Data/documents.catalog.json
  - backend/src/API/App_Data/Documents/{documentId}/Versions/v{n}.docx
  - backend/src/API/App_Data/demo.docx

## Endpoints activos

### Integracion ONLYOFFICE

- GET /api/v1/onlyoffice/config/{documentId}
- GET /api/v1/onlyoffice/files/{documentId}
- POST /api/v1/onlyoffice/callback/{documentId}

### Gestion documental

- GET /api/v1/documents
- GET /api/v1/documents/{documentId}
- POST /api/v1/documents
- POST /api/v1/documents/upload
- POST /api/v1/documents/{documentId}/duplicate
- DELETE /api/v1/documents/{documentId}
- POST /api/v1/documents/{documentId}/restore
- GET /api/v1/documents/{documentId}/versions
- POST /api/v1/documents/{documentId}/versions/upload
- POST /api/v1/documents/{documentId}/versions/{versionNumber}/restore
- GET /api/v1/documents/{documentId}/history

## Configuracion local

La configuracion de desarrollo vigente para ONLYOFFICE esta en backend/src/API/appsettings.Development.json:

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

Notas importantes:

- Angular puede consumir el backend por localhost.
- El contenedor de ONLYOFFICE no debe usar localhost para llamar al backend del host.
- Para que ONLYOFFICE alcance el host Windows, el backend debe generar URLs con host.docker.internal.
- La firma JWT se genera manualmente con HMAC SHA-256 porque ONLYOFFICE acepta este secreto local y la emision JWT estandar de .NET impone restricciones mas estrictas de longitud.

## Arranque desde cero

### 1. Levantar ONLYOFFICE Docs en Docker

```powershell
docker rm -f onlyoffice-documentserver
docker run -d --name onlyoffice-documentserver -p 8083:80 -e JWT_ENABLED=true -e JWT_SECRET=onlyoffice-secret-key onlyoffice/documentserver
```

### 2. Restaurar y arrancar el backend

```powershell
Set-Location backend
dotnet restore FormaOnly.sln
dotnet run --project src/API/FormaOnly.API.csproj --urls http://localhost:5020
```

### 3. Instalar dependencias y arrancar el frontend

```powershell
Set-Location frontend
npm install
npm start -- --host 127.0.0.1 --port 4201
```

### 4. Abrir la pantalla de trabajo

URL de trabajo:

```text
http://127.0.0.1:4201/onlyoffice
```

## Orden de copiado a un proyecto nuevo

Si quieres replicar esta integracion en otro proyecto con la misma base, copia en este orden:

1. backend/src/API/Program.cs
2. backend/src/API/appsettings.Development.json
3. backend/src/API/Services/DocumentCatalogService.cs
4. backend/src/API/Controllers/DocumentsController.cs
5. backend/src/API/Controllers/OnlyOfficeController.cs
6. frontend/package.json
7. frontend/src/app/app-routing.module.ts
8. frontend/src/app/app.module.ts
9. frontend/src/app/onlyoffice-page.component.ts
10. frontend/src/app/onlyoffice-page.component.html
11. frontend/src/app/onlyoffice-page.component.scss
12. backend/src/API/App_Data/demo.docx

## Bloque equivalente de package.json

Fichero: frontend/package.json

```json
{
  "name": "formaonly-app",
  "version": "0.0.0",
  "scripts": {
    "ng": "ng",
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

## Comandos de arranque para un proyecto nuevo

### Backend

```powershell
Set-Location backend
dotnet restore FormaOnly.sln
dotnet build FormaOnly.sln
dotnet run --project src/API/FormaOnly.API.csproj --urls http://localhost:5020
```

### Frontend

```powershell
Set-Location frontend
npm install
npm start -- --host 127.0.0.1 --port 4201
```

### Docker ONLYOFFICE

```powershell
docker rm -f onlyoffice-documentserver
docker run -d --name onlyoffice-documentserver -p 8083:80 -e JWT_ENABLED=true -e JWT_SECRET=onlyoffice-secret-key onlyoffice/documentserver
```

## Validacion realizada en esta fase

Se ha comprobado durante la integracion que:

- El backend compila y responde en el puerto 5020.
- El frontend compila y sirve la pantalla en el puerto 4201.
- ONLYOFFICE abre el editor sin error de token.
- Guardar fuerza callback con creacion de nueva version.
- Guardar como crea un nuevo documento real.
- Nuevo fichero crea un documento inicial desde la semilla.
- El resumen de version activa y el historico se refrescan tras guardar.

## Nota sobre demo.docx

El archivo backend/src/API/App_Data/demo.docx es binario y no se representa en Markdown. Para replicarlo en otro proyecto:

1. crea la carpeta backend/src/API/App_Data
2. copia cualquier .docx valido
3. renombralo como demo.docx

## Archivos clave de la solucion actual

- backend/src/API/Program.cs
- backend/src/API/appsettings.Development.json
- backend/src/API/Services/DocumentCatalogService.cs
- backend/src/API/Controllers/DocumentsController.cs
- backend/src/API/Controllers/OnlyOfficeController.cs
- frontend/package.json
- frontend/src/app/app-routing.module.ts
- frontend/src/app/app.module.ts
- frontend/src/app/onlyoffice-page.component.ts
- frontend/src/app/onlyoffice-page.component.html
- frontend/src/app/onlyoffice-page.component.scss

## Siguiente endurecimiento recomendado

- Validar JWT tambien en el callback si vas a cerrar el circuito de seguridad.
- Mover la persistencia documental desde App_Data a Infrastructure si este flujo deja de ser solo local.
- Añadir limpieza o ignorado explicito para App_Data/Documents y documents.catalog.json si no quieres versionar datos generados de pruebas.
