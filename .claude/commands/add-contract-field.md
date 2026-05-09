# Skill: Añadir Campo al Contrato

Añade un nuevo campo a la entidad `Contract` propagándolo por todas las capas del proyecto.

## Campo a añadir: $ARGUMENTS

Sigue este orden exacto para no romper nada:

### 1. Dominio — `backend/src/Domain/Entities/Contract.cs`

Añadir la propiedad con `private set`:
```csharp
/// <summary>Descripción del campo en español.</summary>
public TipoDato NombreCampo { get; private set; }
```

Si es un campo complejo con validación, crear un **Value Object** en `Domain/ValueObjects/`.

Añadir el parámetro en el método `Contract.Create(...)` y en `Contract.Update(...)` si es editable.

### 2. Infraestructura — `backend/src/Infrastructure/Data/Configurations/ContractConfiguration.cs`

Añadir la configuración de la columna:
```csharp
builder.Property(c => c.NombreCampo)
    .HasColumnName("nombre_campo")
    .HasMaxLength(250)  // ajustar según tipo
    .IsRequired();      // o no, según si es nullable
```

Si es un Value Object, añadir el conversor:
```csharp
.HasConversion(vo => vo.Value, v => ValueObject.Create(v))
```

### 3. DTOs — `backend/src/Application/Contracts/DTOs/`

Añadir el campo en:
- `ContractDto.cs` — campo de salida con documentación
- `CreateContractDto.cs` — si el campo se recibe al crear
- `UpdateContractDto.cs` — si el campo es editable

### 4. AutoMapper — `backend/src/Application/Mappings/AutoMapperProfile.cs`

Si el campo es un Value Object, añadir el mapeo explícito:
```csharp
.ForMember(dest => dest.NombreCampo, opt => opt.MapFrom(src => src.NombreCampo.Value))
```

Si es un tipo primitivo, AutoMapper lo mapea automáticamente (no hay que hacer nada).

### 5. Handler de Creación — `CreateContractCommandHandler.cs`

Pasar el nuevo campo en la llamada a `Contract.Create(...)`.

### 6. Handler de Actualización — `UpdateContractCommandHandler.cs`

Pasar el nuevo campo en la llamada a `contract.Update(...)`.

### 7. Frontend — Modelo TypeScript

`frontend/src/app/core/models/contract.model.ts`:
- Añadir el campo a la interfaz `Contract`
- Añadir el campo a `CreateContractDto` si aplica
- Añadir el campo a `UpdateContractDto` si aplica
- Si es un enum, añadir el array de opciones (ej: `NUEVAS_OPCIONES = [...]`)

### 8. Frontend — Formulario

`frontend/src/app/features/contracts/form/contract-form.component.ts`:
- Añadir el control en `buildForm()` con los validadores adecuados
- Si es un enum o select, el campo debe estar en la sección correspondiente del template

`frontend/src/app/features/contracts/form/contract-form.component.html`:
- Añadir el campo en la sección del formulario correspondiente
- Usar el mismo patrón de los otros campos (label, input/select, error-text)

### 9. Frontend — Listado (si aplica)

Si el campo debe ser visible en el listado:
`frontend/src/app/features/contracts/list/contracts-list.component.html`:
- Añadir columna `<th>` en el `<thead>`
- Añadir celda `<td>` en el `<tbody>` con `@for`

### 10. Migración EF Core

Después de hacer todos los cambios, indicar al usuario:
```bash
cd backend/src/API
dotnet ef migrations add Add<NombreCampo>ToContract --project ../Infrastructure
dotnet ef database update --project ../Infrastructure
```

---

## Checklist

- [ ] Propiedad añadida en `Contract.cs` con setter privado
- [ ] Parámetro en `Contract.Create()` y/o `Contract.Update()`
- [ ] Columna configurada en `ContractConfiguration.cs` (snake_case)
- [ ] Campo en los 3 DTOs según si aplica (salida/entrada-crear/entrada-editar)
- [ ] Mapeo AutoMapper si es Value Object
- [ ] Handlers actualizados (Create y Update)
- [ ] Interfaz TypeScript actualizada
- [ ] Formulario Angular actualizado (control + validación + template)
- [ ] Listado actualizado (si el campo debe mostrarse)
- [ ] Tests actualizados (al menos el test de `Contract.Create()`)
- [ ] Migración EF Core pendiente (informar al usuario)
