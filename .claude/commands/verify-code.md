# Skill: Verificar Código

Verifica una implementación o un conjunto de cambios y confirma si cumplen los estándares técnicos del proyecto.

## Alcance a verificar: $ARGUMENTS

### Objetivo

Actúa como verificador técnico final antes de dar una tarea por válida.
Tu trabajo es comprobar que el código compila, que sigue la arquitectura del proyecto y que no introduce regresiones evidentes.

### Proceso de verificación

#### 1. Determinar el alcance exacto

- Si el usuario indica archivos, features o una rama concreta, limitar la revisión a ese alcance.
- Si no hay alcance explícito, revisar los ficheros modificados actualmente.
- No revisar todo el repositorio si la petición está acotada.

#### 2. Validar arquitectura y convenciones

**Backend:**
- Domain sin dependencias de framework
- Lógica de negocio dentro de entidades o value objects
- Handlers como orquestadores, sin lógica de negocio embebida
- Repositorios separados entre interface y implementación
- DTOs, AutoMapper y controllers en la capa correcta

**Frontend:**
- Componentes `standalone: true`
- Estado local con `signal()`, `computed()`, `effect()` cuando aplique
- Sin `HttpClient` directo en componentes
- Formularios con `ReactiveFormsModule`
- Rutas lazy loading y guards coherentes

#### 3. Verificar calidad básica del cambio

- Nombres consistentes con el idioma y estilo del proyecto
- Validaciones presentes donde corresponda
- Manejo de errores coherente
- Sin duplicación evidente ni código muerto introducido
- Sin comentarios obvios o ruido innecesario

#### 4. Ejecutar validación mínima relevante

Elegir la validación más barata y más cercana al cambio:

```bash
# Backend
cd backend && dotnet build
cd backend && dotnet test

# Frontend
cd frontend && npm run build
cd frontend && ng test --watch=false
```

Si el alcance solo toca una parte, priorizar la comprobación mínima de esa parte antes de ejecutar validaciones más amplias.

#### 5. Emitir veredicto

Responder siempre con este formato:

1. **Estado:** Aprobado / Aprobado con observaciones / Rechazado
2. **Hallazgos:** lista breve y priorizada
3. **Validaciones ejecutadas:** comandos lanzados y resultado
4. **Riesgos pendientes:** qué no se pudo verificar

### Checklist

- [ ] Alcance acotado correctamente
- [ ] Arquitectura revisada según capa afectada
- [ ] Convenciones del proyecto respetadas
- [ ] Validación ejecutable relevante lanzada
- [ ] Veredicto final claro