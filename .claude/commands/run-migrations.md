# Skill: Gestionar Migraciones EF Core

Crea, aplica o revierte migraciones de Entity Framework Core en el proyecto.

## Instrucciones: $ARGUMENTS

### Contexto del proyecto

- **Proyecto API (startup):** `backend/src/API/ElectricityCommercializer.API.csproj`
- **Proyecto Infrastructure (migraciones):** `backend/src/Infrastructure/ElectricityCommercializer.Infrastructure.csproj`
- **DbContext:** `ElectricityCommercializer.Infrastructure.Data.AppDbContext`
- **Proveedor:** PostgreSQL (Npgsql)

Todos los comandos `dotnet ef` deben ejecutarse **desde el directorio `backend/src/API/`** pasando `--project ../Infrastructure`.

---

### Crear nueva migración

```bash
cd backend/src/API
dotnet ef migrations add <NombreMigracion> \
  --project ../Infrastructure \
  --startup-project .
```

**Convención de nombres:**
- `Initial` — Primera migración con todo el esquema
- `Add<Campo>To<Tabla>` — Añadir campo
- `Remove<Campo>From<Tabla>` — Eliminar campo
- `Add<Tabla>Table` — Nueva entidad/tabla
- `Add<NombreIndice>Index` — Nuevo índice
- `Rename<Campo>In<Tabla>` — Renombrar columna

---

### Aplicar migraciones pendientes

```bash
# Desarrollo (usa cadena de conexión de appsettings.Development.json)
cd backend/src/API
dotnet ef database update --project ../Infrastructure

# Producción (especificar cadena de conexión explícita)
dotnet ef database update \
  --project ../Infrastructure \
  --connection "Host=prod-server;Port=5432;Database=electricity_commercializer;Username=postgres;Password=<pwd>"
```

---

### Ver estado de migraciones

```bash
cd backend/src/API
dotnet ef migrations list --project ../Infrastructure
```

Muestra todas las migraciones y cuáles están aplicadas (marcadas con `(Pending)` si no).

---

### Revertir la última migración

```bash
# Revertir la BD a la migración anterior
cd backend/src/API
dotnet ef database update <NombreMigracionAnterior> --project ../Infrastructure

# Eliminar el archivo de migración (si aún no está aplicada en prod)
dotnet ef migrations remove --project ../Infrastructure
```

---

### Generar script SQL (para producción sin CLI)

```bash
cd backend/src/API
dotnet ef migrations script \
  --project ../Infrastructure \
  --output migrations.sql \
  --idempotent
```

El flag `--idempotent` hace el script seguro para ejecutar varias veces.

---

### Verificar que no hay cambios pendientes de migrar

```bash
cd backend/src/API
dotnet ef migrations has-pending-model-changes --project ../Infrastructure
```

Devuelve exit code 1 si hay cambios en el modelo sin migración correspondiente.

---

## Qué revisar tras crear una migración

Abrir el archivo generado en `backend/src/Infrastructure/Migrations/<timestamp>_<Nombre>.cs` y verificar:

1. Las columnas tienen los tipos correctos de PostgreSQL (`varchar`, `text`, `integer`, `numeric`, `jsonb`, `uuid`, `timestamptz`)
2. Los índices están definidos correctamente
3. Las claves foráneas son correctas
4. No hay operaciones destructivas inesperadas (DROP TABLE, DROP COLUMN)
5. Los valores por defecto son correctos (`defaultValue: false` para `is_deleted`)

Si algo está mal, ejecutar `dotnet ef migrations remove` y corregir la configuración en `Infrastructure/Data/Configurations/`.

---

## Problemas frecuentes

### Error: `No project was found`
Verificar que estás en el directorio `backend/src/API/` y que el `.csproj` existe.

### Error: `Unable to create an object of type 'AppDbContext'`
El `AppDbContext` necesita un constructor que acepte `DbContextOptions<AppDbContext>`. Ya está configurado. Verificar que `Program.cs` registra el DbContext correctamente.

### Error: `Column 'x' cannot be cast automatically to type integer`
PostgreSQL no hace conversiones automáticas de tipo. Si cambias el tipo de una columna, hay que añadir un `USING` en la migración manualmente:
```csharp
migrationBuilder.Sql("ALTER TABLE contracts ALTER COLUMN tarifa TYPE integer USING tarifa::integer;");
```
