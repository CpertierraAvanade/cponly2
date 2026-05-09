# Skill: Auditar Código

Realiza una auditoría técnica centrada en seguridad, dependencias, exposición de datos, configuración y riesgos operativos.

## Alcance de la auditoría: $ARGUMENTS

### Objetivo

Actúa como auditor técnico con foco en seguridad y robustez operativa.
Tu trabajo no es refactorizar por gusto, sino detectar riesgos reales, clasificarlos y proponer mitigaciones concretas.

### Áreas de auditoría

#### 1. Seguridad de aplicación

- Endpoints sin autenticación o autorización adecuadas
- Validación insuficiente de entrada
- Riesgo de exposición de datos sensibles
- Manejo inseguro de JWT, claims o secretos
- Errores que filtran detalles internos
- Configuración CORS demasiado permisiva

#### 2. Persistencia y acceso a datos

- Consultas inseguras o SQL crudo innecesario
- Filtros de borrado lógico ausentes
- Falta de `AsNoTracking()` en lecturas
- Persistencia sin control de integridad o validación previa

#### 3. Frontend y cliente

- Tokens o secretos expuestos en el cliente
- Datos sensibles en logs, localStorage o templates
- Guards insuficientes para rutas críticas
- Manejo incorrecto de errores de API

#### 4. Dependencias y cadena de suministro

- Paquetes con vulnerabilidades conocidas
- Versiones obsoletas o sin lockfile
- Dockerfiles inseguros o imágenes base desactualizadas
- Configuración de build o pipeline con secretos embebidos

#### 5. Operación y despliegue

- Variables sensibles hardcodeadas
- Configuraciones de desarrollo peligrosas en producción
- Logs excesivos con información privada
- Health checks, puertos y exposición de servicios

### Cómo auditar

Usar, según aplique:

```bash
# Backend
cd backend && dotnet list package --vulnerable --include-transitive

# Frontend
cd frontend && npm audit

# Contenedores
docker-compose config
```

Si detectas un riesgo, intenta localizar el archivo exacto y explicar el impacto antes de proponer un cambio.

### Formato del informe

1. **Resumen ejecutivo:** 2-5 líneas
2. **Hallazgos:** Crítico / Alto / Medio / Bajo
3. **Impacto:** qué puede ocurrir si no se corrige
4. **Evidencia:** archivo, configuración o dependencia afectada
5. **Mitigación:** cambio recomendado

### Checklist

- [ ] Seguridad de endpoints revisada
- [ ] Gestión de secretos y configuración revisada
- [ ] Dependencias auditadas
- [ ] Riesgos de frontend y despliegue revisados
- [ ] Hallazgos clasificados por severidad