# Skill: Añadir Nuevo Rol de Usuario

Añade un nuevo rol de acceso al sistema propagando los cambios en todas las capas.

## Rol a añadir: $ARGUMENTS

### 1. Backend — Seed de datos

En la migración correspondiente o en el seed inicial, añadir el rol a la tabla `roles`:

```csharp
// En Infrastructure/Data/Migrations/<fecha>_AddRole<Nombre>.cs
migrationBuilder.InsertData(
    table: "roles",
    columns: new[] { "id", "name", "description", "created_at", "created_by", "is_deleted" },
    values: new object[] {
        Guid.NewGuid(),
        "<NombreRol>",
        "<Descripción de los permisos>",
        DateTime.UtcNow,
        "system",
        false
    });
```

### 2. Backend — Autorización en Controllers

Identificar qué endpoints deben ser accesibles para el nuevo rol.
Actualizar los atributos `[Authorize(Roles = "...")]`:

```csharp
// Ejemplo: permitir al nuevo rol crear contratos
[HttpPost]
[Authorize(Roles = "Admin,Comercial,Supervisor,<NuevoRol>")]
public async Task<IActionResult> Create(...) { ... }
```

Revisar estos controllers:
- `ContractsController.cs` — operaciones sobre contratos
- `AuthController.cs` — no necesita roles (público)

### 3. Frontend — AuthStateService

`frontend/src/app/core/auth/auth.state.ts`

Si el nuevo rol tiene permisos especiales, añadir un computed signal:

```typescript
/** Indica si el usuario puede <descripción del permiso>. */
readonly can<PermisoespecialDelRol> = computed(() =>
  this.roles().some(r => ['Admin', '<NuevoRol>'].includes(r))
);
```

### 4. Frontend — Guards de Ruta

Si el nuevo rol necesita acceso a rutas restringidas, actualizar `app.routes.ts`:

```typescript
{
  path: 'ruta-restringida',
  canActivate: [roleGuard],
  data: { roles: ['Admin', '<NuevoRol>'] }, // añadir aquí
  loadComponent: () => import('...').then(m => m.ComponenteRestringido)
}
```

### 5. Frontend — Templates con control de visibilidad

Buscar en los templates cualquier `@if (authState.isAdmin())` o `@if (authState.canManageContracts())` que deba incluir el nuevo rol y actualizar el computed signal correspondiente en `AuthStateService`.

Ejemplo en templates:
```html
@if (authState.can<PermisoespecialDelRol>()) {
  <button (click)="accionRestringida()">Acción del nuevo rol</button>
}
```

### 6. Documentación

Actualizar `CLAUDE.md` en la sección **Roles de Usuario**:

```markdown
| `<NuevoRol>` | <descripción de permisos> |
```

Actualizar `docs/api-reference.md` en los endpoints afectados.

---

## Checklist

- [ ] Rol insertado en el seed/migración de BD
- [ ] Endpoints del controller actualizados con el nuevo rol
- [ ] Computed signal añadido en `AuthStateService` (si aplica)
- [ ] Rutas en `app.routes.ts` actualizadas (si aplica)
- [ ] Templates actualizados con `@if` del nuevo permiso
- [ ] `CLAUDE.md` tabla de roles actualizada
- [ ] `docs/api-reference.md` actualizado
- [ ] Migración EF Core creada y aplicada
