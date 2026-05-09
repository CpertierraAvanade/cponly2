# Skill: Diagnosticar y Corregir un Bug

Analiza y corrige un bug en el proyecto SAYRU.

## Bug reportado: $ARGUMENTS

### Proceso de diagnóstico

#### 1. Identificar la capa afectada

| Síntoma | Capa probable |
| --- | --- |
| Error 4xx/5xx en la API | API o Application |
| Datos incorrectos en BD | Domain o Infrastructure |
| Validación no funciona | Domain (Value Object o Entidad) |
| Token JWT inválido | Infrastructure (JwtService) |
| Pantalla en blanco Angular | Frontend (routing o componente) |
| Signal no actualiza la UI | Frontend (Signals / computed) |
| Formulario no valida | Frontend (ReactiveFormsModule) |
| Petición HTTP falla | Frontend (Interceptor o Servicio) |

#### 2. Localizar el código afectado

**Backend — rastrear por capa:**

```text
HTTP Request
  → API/Controllers/<X>Controller.cs
    → Application/<X>/Commands o Queries/<X>Handler.cs
      → Domain/Entities/<X>.cs  (lógica de negocio)
      → Infrastructure/Repositories/<X>Repository.cs  (persistencia)
```

**Frontend — rastrear por capa:**

```text
Interacción usuario
  → features/<x>/<x>.component.ts  (estado + lógica)
    → features/<x>/services/<x>.service.ts  (HTTP)
      → core/interceptors/auth.interceptor.ts  (JWT)
        → API
```

#### 3. Revisar los puntos más comunes de error

**Backend:**

- Value Objects: verificar que el método `Create()` lanza la excepción correcta
- Repositorios: verificar que el filtro WHERE está presente en `GetByCupsAsync` y similares
- Handlers: verificar que se llama a `SaveChangesAsync()` después de `AddAsync/Update`
- AutoMapper: verificar que los Value Objects tienen conversor en el perfil
- Global Query Filter: si una entidad no aparece, verificar `IsDeleted`
- JWT: verificar que los claims del token coinciden con los que usa la API

**Frontend:**

- Signals: no mutar el valor directamente — usar `.set()` o `.update()`
- Computed: no tienen efectos secundarios — no llamar al servidor dentro de `computed()`
- Formularios: verificar que `formControlName` coincide exactamente con la key en `FormGroup`
- Guards: verificar que `canActivate` devuelve `true` o `UrlTree`, nunca `undefined`
- Interceptor: verificar que el token existe en localStorage antes de adjuntarlo

#### 4. Corregir con precisión mínima

- **NO refactorizar** código que no está relacionado con el bug
- **NO añadir** validaciones extra que no correspondan al bug reportado
- **NO cambiar** la arquitectura para arreglar un bug puntual
- Corregir **solo** la línea o bloque mínimo necesario

#### 5. Verificar que la corrección no rompe otros tests

Después de corregir:

```bash
# Backend
cd backend && dotnet test

# Frontend
cd frontend && ng test --watch=false
```

Si algún test falla por el cambio, actualizar **solo** los tests afectados directamente por la corrección.

---

## Formato de respuesta al usuario

1. **Causa raíz:** explicación en 1-2 líneas de por qué fallaba
2. **Archivo(s) modificado(s):** ruta exacta y línea
3. **Cambio aplicado:** diff o descripción concisa
4. **Cómo verificarlo:** comando o paso de prueba
