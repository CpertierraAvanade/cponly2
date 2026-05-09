# Skills de Agente — SAYRU

Comandos personalizados disponibles en este proyecto para Claude Code.
Úsalos escribiendo `/nombre-del-skill` seguido de los argumentos necesarios.

## Comandos Disponibles

| Comando | Uso | Ejemplo |
| --- | --- | --- |
| `/add-entity` | Añade una nueva entidad DDD completa (todas las capas) | `/add-entity Factura` |
| `/add-contract-field` | Añade un campo nuevo al contrato en todas las capas | `/add-contract-field DireccionSuministro (string, obligatorio)` |
| `/add-endpoint` | Añade un endpoint REST con su Command/Query y Handler | `/add-endpoint GET /contracts/{id}/archivos` |
| `/add-angular-feature` | Crea una nueva feature Angular completa (lista + form) | `/add-angular-feature Facturas` |
| `/add-value-object` | Crea un Value Object inmutable con tests | `/add-value-object CodigoPostal (5 dígitos)` |
| `/add-role` | Añade un nuevo rol de usuario con sus permisos | `/add-role Auditor (solo lectura)` |
| `/run-migrations` | Gestiona migraciones EF Core (crear, aplicar, revertir) | `/run-migrations crear AddDireccionToContracts` |
| `/fix-bug` | Diagnostica y corrige un bug reportado | `/fix-bug El CUPS no valida correctamente los últimos 2 caracteres` |
| `/review-pr` | Revisa los cambios de una rama contra los estándares | `/review-pr feature/nueva-funcionalidad` |
| `/verify-code` | Verifica implementación, convenciones y validación mínima ejecutable | `/verify-code cambios de la rama actual` |
| `/review-ux-ui` | Revisa UX, UI, accesibilidad y fricción de una pantalla o flujo | `/review-ux-ui formulario de alta de contratos` |
| `/audit-code` | Audita seguridad, dependencias, secretos y riesgos operativos | `/audit-code backend + docker + frontend` |

## Cómo funcionan los Skills

Los skills están definidos como ficheros Markdown en `.claude/commands/`.
Cada fichero contiene instrucciones detalladas que Claude sigue paso a paso.
El texto `$ARGUMENTS` en el fichero es reemplazado por lo que escribes tras el nombre del skill.

## Documentación del Proyecto

| Fichero | Contenido |
| --- | --- |
| `CLAUDE.md` | Reglas de arquitectura, convenciones, comandos habituales |
| `README.md` | Inicio rápido, prerequisitos, usuarios iniciales |
| `docs/architecture.md` | DDD, CQRS, diagramas de capas y flujos |
| `docs/api-reference.md` | Todos los endpoints REST con ejemplos JSON |
| `docs/database-schema.md` | Tablas, columnas, tipos, índices, migraciones |
| `docs/deployment.md` | Infraestructura Azure, pipelines, variables de entorno |
| `docs/development-setup.md` | Configuración local paso a paso, problemas frecuentes |
