# Skill: Añadir Nueva Entidad de Dominio

Añade una nueva entidad siguiendo la arquitectura DDD del proyecto en C:\perti\sayrutorre.

## Instrucciones para el agente

El usuario quiere añadir la entidad: **$ARGUMENTS**

Sigue **exactamente** este orden:

### 1. Dominio (`backend/src/Domain/`)

**a) Crear la entidad** en `Entities/<NombreEntidad>.cs`:
- Hereda de `BaseEntity`
- Constructor privado (EF Core)
- Método estático `Create(...)` con todas las validaciones
- Métodos `Update(...)` y `Delete(...)` si aplica
- Documentación XML `///` en español en todos los miembros

**b) Crear el repositorio** en `Repositories/I<NombreEntidad>Repository.cs`:
- `GetByIdAsync`, `GetAllAsync`, `AddAsync`, `Update`, `SaveChangesAsync` como mínimo
- Métodos de búsqueda específicos del negocio si aplica

**c) Si necesita Value Objects**, crearlos en `ValueObjects/` siguiendo el patrón de `Cups.cs` (inmutable, método `Create()` estático, `IEquatable<T>`).

**d) Si necesita Enums**, crearlos en `Enums/` con todos los valores del dominio eléctrico español.

### 2. Infraestructura (`backend/src/Infrastructure/`)

**a) Configuración EF Core** en `Data/Configurations/<NombreEntidad>Configuration.cs`:
- Implementa `IEntityTypeConfiguration<NombreEntidad>`
- Nombre de tabla en snake_case
- Columnas en snake_case
- Conversores para Value Objects (`.HasConversion(vo => vo.Value, v => VO.Create(v))`)
- Índices necesarios
- Ignorar propiedades calculadas (`.Ignore(e => e.PropiCalc)`)

**b) Repositorio** en `Repositories/<NombreEntidad>Repository.cs`:
- Implementa la interfaz del dominio
- Usar `.AsNoTracking()` en lecturas
- `GetAllAsync` con paginación y búsqueda

**c) Registrar en DependencyInjection.cs**:
```csharp
services.AddScoped<I<NombreEntidad>Repository, <NombreEntidad>Repository>();
```

**d) Añadir DbSet en AppDbContext.cs**:
```csharp
public DbSet<<NombreEntidad>> <NombreEntidades> => Set<<NombreEntidad>>();
```
Y añadir el global query filter si tiene `IsDeleted`.

### 3. Aplicación (`backend/src/Application/`)

Crear en `<NombreEntidades>/`:
- `DTOs/<NombreEntidad>Dto.cs` — DTO de salida
- `DTOs/Create<NombreEntidad>Dto.cs` — DTO de entrada para creación
- `DTOs/Update<NombreEntidad>Dto.cs` — DTO de entrada para actualización
- `Commands/Create<NombreEntidad>/Create<NombreEntidad>Command.cs` + `Handler.cs`
- `Commands/Update<NombreEntidad>/Update<NombreEntidad>Command.cs` + `Handler.cs`
- `Commands/Delete<NombreEntidad>/Delete<NombreEntidad>Command.cs` + `Handler.cs`
- `Queries/Get<NombreEntidad>/Get<NombreEntidad>Query.cs` + `Handler.cs`
- `Queries/Get<NombreEntidades>/Get<NombreEntidades>Query.cs` + `Handler.cs` (paginado)

**Añadir mapeo en `Mappings/AutoMapperProfile.cs`:**
```csharp
CreateMap<<NombreEntidad>, <NombreEntidad>Dto>()
    .ForMember(dest => dest.Campo, opt => opt.MapFrom(src => src.ValueObject.Value));
```

### 4. API (`backend/src/API/`)

Crear `Controllers/<NombreEntidades>Controller.cs`:
- `[Authorize]` en clase
- GET (paginado), GET/{id}, POST, PUT/{id}, DELETE/{id}
- `[Authorize(Roles = "Admin")]` en DELETE
- Usar `User.FindFirstValue(ClaimTypes.Email)` para auditoría

### 5. Tests (`backend/tests/`)

- `Domain.Tests/Entities/<NombreEntidad>Tests.cs` — tests de creación y reglas de negocio
- `Application.Tests/<NombreEntidades>/Create<NombreEntidad>CommandHandlerTests.cs` — tests con Moq

### 6. Frontend (`frontend/src/app/`)

- `core/models/<nombre-entidad>.model.ts` — interfaces TypeScript
- `features/<nombre-entidades>/services/<nombre-entidad>.service.ts` — servicio HTTP
- `features/<nombre-entidades>/list/<nombre-entidades>-list.component.ts/html/scss` — listado con Signals
- `features/<nombre-entidades>/form/<nombre-entidad>-form.component.ts/html/scss` — formulario

**Añadir rutas en `app.routes.ts`:**
```typescript
{
  path: '<nombre-entidades>',
  canActivate: [authGuard],
  children: [...]
}
```

**Añadir enlace en `navbar.component.html`.**

### 7. Migración EF Core

Al terminar, indicar al usuario que ejecute:
```bash
cd backend/src/API
dotnet ef migrations add Add<NombreEntidad>Entity --project ../Infrastructure
dotnet ef database update --project ../Infrastructure
```

---

## Checklist Final

- [ ] Entidad en Domain sin dependencias externas
- [ ] Value Objects con validación en `Create()` estático
- [ ] Configuración EF Core con snake_case y conversores de VOs
- [ ] DbSet en AppDbContext + global query filter
- [ ] Repositorio registrado en DependencyInjection.cs
- [ ] Commands y Queries con sus handlers
- [ ] Mapeo en AutoMapperProfile.cs
- [ ] Controller REST con `[Authorize]` y roles
- [ ] Tests unitarios domain + application
- [ ] Componentes Angular standalone con Signals
- [ ] Rutas lazy loading en app.routes.ts
- [ ] Instrucción de migración EF Core al usuario
