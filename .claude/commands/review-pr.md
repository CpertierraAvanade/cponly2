# Skill: Revisar Pull Request

Revisa los cambios de una rama o PR verificando que cumplen los estándares del proyecto.

## PR / Rama a revisar: $ARGUMENTS

### Checklist de revisión

#### Arquitectura y DDD

- [ ] El código nuevo está en la capa correcta (Domain/Application/Infrastructure/API)
- [ ] El Domain no tiene referencias a EF Core, MediatR ni librerías externas
- [ ] La lógica de negocio está en la entidad, no en el handler ni el controller
- [ ] Los Value Objects son inmutables y se crean con método estático `Create()`
- [ ] Los repositorios siguen el patrón interface (Domain) + implementación (Infrastructure)

#### Backend — Calidad del Código

- [ ] Todos los métodos públicos tienen documentación XML `///` en español
- [ ] Los handlers usan `NotFoundException` del namespace correcto
- [ ] Los imports de `Domain.Entities` están presentes donde se usa `nameof(Entidad)`
- [ ] `SaveChangesAsync()` se llama tras `AddAsync()` o `Update()`
- [ ] Se usa `AsNoTracking()` en consultas de solo lectura
- [ ] Los enums tienen todos sus valores documentados
- [ ] No hay lógica SQL cruda (solo LINQ o métodos del repositorio)

#### Frontend — Calidad del Código

- [ ] Los componentes son `standalone: true`
- [ ] El estado local usa `signal()`, no `BehaviorSubject` ni propiedades mutables
- [ ] Los datos derivados usan `computed()`, no lógica en el template
- [ ] Los formularios usan `ReactiveFormsModule` con `FormBuilder`
- [ ] No hay llamadas a `HttpClient` directamente en componentes
- [ ] Los `@for` tienen `track` definido
- [ ] Los templates usan la sintaxis nueva `@if` / `@for` / `@else`

#### Seguridad

- [ ] Los endpoints nuevos tienen `[Authorize]`
- [ ] Los endpoints de escritura tienen `[Authorize(Roles = "...")]` con los roles correctos
- [ ] No hay credenciales, secretos ni cadenas de conexión hardcodeadas
- [ ] La entrada del usuario se valida antes de llegar a la entidad de dominio
- [ ] No hay SQL injection (solo parámetros EF Core, nunca string interpolation en queries)

#### Tests

- [ ] Hay tests para las reglas de negocio nuevas en Domain.Tests
- [ ] Hay tests para los handlers nuevos en Application.Tests con Moq
- [ ] Los tests siguen la convención `Method_Scenario_ExpectedResult`
- [ ] Los tests no dependen de datos externos (BD, APIs, ficheros)

#### Documentación

- [ ] `docs/api-reference.md` actualizado si hay endpoints nuevos/modificados
- [ ] `CLAUDE.md` actualizado si hay cambios arquitecturales relevantes
- [ ] `docs/database-schema.md` actualizado si hay cambios en el esquema

#### Migraciones

- [ ] Si hay cambios en entidades, hay una migración EF Core correspondiente
- [ ] La migración no tiene operaciones destructivas inesperadas (DROP sin intención)
- [ ] Los nombres de columnas siguen el estándar snake_case

---

### Cómo ejecutar la revisión

```bash
# Ver los ficheros cambiados respecto a main
git diff main...HEAD --name-only

# Ver el diff completo
git diff main...HEAD

# Ejecutar los tests para verificar que nada se rompe
cd backend && dotnet test
cd frontend && ng test --watch=false
```

### Formato de la revisión

Para cada problema encontrado, reportar:
1. **Severidad:** Bloqueante / Importante / Sugerencia
2. **Archivo y línea:** ruta exacta
3. **Descripción:** qué está mal y por qué
4. **Sugerencia:** cómo corregirlo
