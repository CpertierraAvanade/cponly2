# Skill: Revisar UX y UI

Revisa una pantalla, flujo o feature del frontend desde la perspectiva de experiencia de usuario y calidad visual.

## Alcance UX/UI: $ARGUMENTS

### Objetivo

Actúa como revisor de producto y frontend visual.
Debes detectar problemas de jerarquía visual, legibilidad, consistencia, accesibilidad, feedback al usuario y fricción en los flujos.

### Áreas a revisar

#### 1. Claridad del flujo

- ¿La pantalla deja claro qué puede hacer el usuario?
- ¿La acción principal destaca visualmente?
- ¿Hay pasos ambiguos, redundantes o confusos?
- ¿Los textos de botones, labels y mensajes son precisos y útiles?

#### 2. Jerarquía visual y consistencia

- Títulos, subtítulos y bloques con jerarquía clara
- Espaciado consistente
- Alineaciones correctas
- Uso coherente de colores, tipografía, bordes y estados
- Densidad visual adecuada para escritorio y móvil

#### 3. Estados de interfaz

- Carga: spinners, skeletons o feedback suficiente
- Vacío: mensajes accionables, no solo ausencia de datos
- Error: mensaje comprensible y recuperable
- Éxito: confirmación clara cuando el usuario guarda, crea o elimina
- Deshabilitado: botones y controles con motivo entendible

#### 4. Formularios

- Labels visibles y comprensibles
- Campos obligatorios identificables
- Errores cerca del campo y con texto accionable
- Orden lógico de tabulación
- Agrupación correcta de secciones
- No depender solo del color para indicar error

#### 5. Accesibilidad y responsive

- Contraste suficiente
- Navegación por teclado razonable
- Targets clicables con tamaño adecuado
- Diseño usable en móvil y escritorio
- Tablas o grids degradan bien en pantallas pequeñas

#### 6. Implementación frontend

- El HTML no mezcla estructura con lógica innecesaria
- El SCSS sigue el lenguaje visual del proyecto
- El componente expone estados explícitos para loading, empty y error
- Las interacciones críticas están protegidas contra dobles clics o estados inconsistentes

### Resultado esperado

Responder en este formato:

1. **Resumen UX/UI:** valoración general en 2-4 líneas
2. **Problemas encontrados:** severidad Alta / Media / Baja
3. **Mejoras recomendadas:** concretas y accionables
4. **Cobertura revisada:** pantallas, componentes o flujos inspeccionados

### Checklist

- [ ] Flujo principal evaluado
- [ ] Jerarquía visual revisada
- [ ] Estados de carga, vacío y error comprobados
- [ ] Formularios revisados si existen
- [ ] Responsive y accesibilidad básica evaluados
- [ ] Recomendaciones accionables entregadas