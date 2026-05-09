# Skill: Añadir Endpoint REST

Añade un nuevo endpoint a la API siguiendo la arquitectura CQRS del proyecto.

## Endpoint a añadir: $ARGUMENTS

### 1. Determinar si es Command o Query

- **Command** (escritura): POST, PUT, PATCH, DELETE → crea/modifica datos
- **Query** (lectura): GET → solo lee datos, sin efectos secundarios

### 2. Crear el Command o Query

**Para un Command:**

`Application/<Entidad>/Commands/<NombreAccion>/<NombreAccion>Command.cs`:
```csharp
/// <summary>Comando para <descripción en español>.</summary>
public record <NombreAccion>Command(<TipoDto> Data, string ExecutedBy) : IRequest<<TipoRetorno>>;
```

**Para una Query:**

`Application/<Entidad>/Queries/<NombreAccion>/<NombreAccion>Query.cs`:
```csharp
/// <summary>Query para <descripción en español>.</summary>
public record <NombreAccion>Query(<parametros>) : IRequest<<TipoRetorno>>;
```

### 3. Crear el Handler

`Application/<Entidad>/Commands/<NombreAccion>/<NombreAccion>CommandHandler.cs`:

```csharp
public class <NombreAccion>CommandHandler : IRequestHandler<<NombreAccion>Command, <TipoRetorno>>
{
    private readonly I<Entidad>Repository _repository;
    private readonly IMapper _mapper;

    public <NombreAccion>CommandHandler(I<Entidad>Repository repository, IMapper mapper)
    {
        _repository = repository;
        _mapper = mapper;
    }

    public async Task<<TipoRetorno>> Handle(<NombreAccion>Command request, CancellationToken cancellationToken)
    {
        // 1. Obtener entidad (si actualiza existente)
        // 2. Llamar al método de dominio (entidad.AccionDeDominio())
        // 3. Persistir (repository.Update / AddAsync + SaveChangesAsync)
        // 4. Mapear y retornar DTO
    }
}
```

**Reglas del handler:**
- Obtener entidad → lanzar `NotFoundException` si no existe
- Lógica de negocio → siempre en la entidad, no en el handler
- Nunca mapear manualmente → usar `_mapper.Map<Dto>(entidad)`

### 4. Crear el DTO si es necesario

Si el endpoint recibe/devuelve un objeto nuevo, crear el DTO en `Application/<Entidad>/DTOs/`.

Si el endpoint devuelve el mismo `<Entidad>Dto` existente, reutilizarlo.

### 5. Añadir el método al Repositorio (si hace falta)

Si el handler necesita una consulta específica que no existe en `I<Entidad>Repository`:

**Interfaz** `Domain/Repositories/I<Entidad>Repository.cs`:
```csharp
/// <summary>Descripción del método en español.</summary>
Task<<TipoRetorno>> <NombreMetodo>Async(<params>, CancellationToken cancellationToken = default);
```

**Implementación** `Infrastructure/Repositories/<Entidad>Repository.cs`:
```csharp
public async Task<<TipoRetorno>> <NombreMetodo>Async(<params>, CancellationToken cancellationToken)
    => await _context.<Entidades>
        .AsNoTracking()
        .Where(e => <condición>)
        .FirstOrDefaultAsync(cancellationToken);
```

### 6. Añadir el Action al Controller

`API/Controllers/<Entidades>Controller.cs`:

```csharp
/// <summary>Descripción del endpoint en español.</summary>
/// <param name="...">Descripción del parámetro.</param>
[HttpGet("{id:guid}/accion")]           // o HttpPost, HttpPut, HttpDelete
[Authorize(Roles = "Admin,Supervisor")] // ajustar roles según necesidad
[ProducesResponseType(StatusCodes.Status200OK)]
[ProducesResponseType(StatusCodes.Status404NotFound)]
public async Task<IActionResult> <NombreAccion>(
    Guid id,
    [FromBody] <DtoEntrada>? dto,       // solo si es POST/PUT
    CancellationToken cancellationToken)
{
    var userEmail = User.FindFirstValue(ClaimTypes.Email) ?? "system";
    var result = await _mediator.Send(new <NombreAccion>Command(id, dto, userEmail), cancellationToken);
    return Ok(result); // o Created/NoContent según el caso
}
```

**Códigos HTTP a usar:**
- `200 Ok` — lectura o actualización exitosa
- `201 Created` + `CreatedAtAction` — creación de nuevo recurso
- `204 NoContent` — eliminación exitosa
- `400 BadRequest` — validación fallida
- `401 Unauthorized` — no autenticado (automático)
- `403 Forbidden` — sin rol requerido (automático)
- `404 NotFound` — recurso no existe

### 7. Actualizar la documentación de la API

Añadir el nuevo endpoint en `docs/api-reference.md` con:
- Método HTTP y ruta
- Parámetros (body, query, path)
- Ejemplo de respuesta JSON
- Códigos de error posibles

---

## Checklist

- [ ] Command/Query con `record` inmutable
- [ ] Handler: obtiene entidad → lógica en dominio → persiste → mapea
- [ ] `NotFoundException` si el recurso no existe
- [ ] Método de repositorio añadido si era necesario (interfaz + implementación)
- [ ] Action en el controller con `[Authorize]` y roles correctos
- [ ] ProducesResponseType para todos los códigos posibles
- [ ] `docs/api-reference.md` actualizado
