# Skill: Añadir Feature Angular

Crea una nueva funcionalidad completa en el frontend Angular 19 del proyecto.

## Feature a crear: $ARGUMENTS

Sigue el patrón establecido en el proyecto (standalone, Signals, lazy loading).

### 1. Modelo de datos — `core/models/<nombre>.model.ts`

```typescript
/** Interfaz de la entidad recibida de la API. */
export interface <NombreEntidad> {
  id: string;
  // ... campos
}

/** DTO de entrada para crear. */
export interface Create<NombreEntidad>Dto { ... }

/** DTO de entrada para actualizar. */
export interface Update<NombreEntidad>Dto { ... }

/** Si tiene enums, exportar como const arrays para los selects. */
export const OPCIONES_X = [
  { value: 1, label: 'Opción 1' },
  ...
];
```

### 2. Servicio HTTP — `features/<nombre>/services/<nombre>.service.ts`

```typescript
@Injectable({ providedIn: 'root' })
export class <Nombre>Service {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiUrl}/<nombre>`;

  getAll(page = 1, pageSize = 20, searchTerm?: string): Observable<PagedResult<<Nombre>>> { ... }
  getById(id: string): Observable<<Nombre>> { ... }
  create(dto: Create<Nombre>Dto): Observable<<Nombre>> { ... }
  update(id: string, dto: Update<Nombre>Dto): Observable<<Nombre>> { ... }
  delete(id: string): Observable<void> { ... }
}
```

### 3. Componente Listado — `features/<nombre>/list/<nombre>-list.component.ts`

Estructura del componente:

```typescript
@Component({ selector: 'app-<nombre>-list', standalone: true, ... })
export class <Nombre>ListComponent implements OnInit {
  // Signals de estado
  readonly pagedResult = signal<PagedResult<<Nombre>> | null>(null);
  readonly isLoading = signal(false);
  readonly errorMessage = signal<string | null>(null);
  readonly searchTerm = signal('');
  readonly currentPage = signal(1);

  // Computed desde los signals
  readonly items = computed(() => this.pagedResult()?.items ?? []);
  readonly total = computed(() => this.pagedResult()?.total ?? 0);
  // ...

  ngOnInit() { this.load(); }
  load() { /* llamada al servicio */ }
  onSearch() { this.currentPage.set(1); this.load(); }
  nextPage() { ... }
  previousPage() { ... }
}
```

**Template HTML:**

- Cabecera con título + botón "Nuevo" (con guard de rol)
- Barra de búsqueda
- Estado vacío con mensaje descriptivo
- Tabla con `@for` y `track item.id`
- Paginación con `hasPreviousPage/hasNextPage`
- Spinner de carga y alerta de error

**SCSS:**

- Usar las variables `$color-primary`, `$color-accent`, `$color-gold`
- Mismo patrón visual que `contracts-list.component.scss`
- Tabla responsiva con hover en filas

### 4. Componente Formulario — `features/<nombre>/form/<nombre>-form.component.ts`

```typescript
@Component({ selector: 'app-<nombre>-form', standalone: true, ... })
export class <Nombre>FormComponent implements OnInit {
  readonly entityId = signal<string | null>(null);
  readonly isEditMode = computed(() => this.entityId() !== null);
  readonly isLoading = signal(false);
  readonly isSaving = signal(false);
  readonly errorMessage = signal<string | null>(null);

  form!: FormGroup;

  ngOnInit() {
    this.buildForm();
    const id = this.route.snapshot.paramMap.get('id');
    if (id && id !== 'new') { this.entityId.set(id); this.loadData(id); }
  }

  private buildForm() { /* ReactiveFormsModule con validadores */ }
  onSubmit() { /* create o update según isEditMode() */ }
  cancel() { this.router.navigate([...']); }
}
```

**Template HTML:**

- Botón "← Volver"
- Título dinámico (`isEditMode() ? 'Editar' : 'Nuevo'`)
- Secciones con `<section class="form-section">` y `section-title` con icono
- Grid de 2 columnas con `form-grid`
- `required` en labels de campos obligatorios
- Mensajes de error con `@if (control.invalid && control.touched)`
- Botones Cancelar + Guardar con spinner

### 5. Rutas — `app/app.routes.ts`

```typescript
{
  path: '<nombre-plural>',
  canActivate: [authGuard],
  children: [
    {
      path: '',
      loadComponent: () => import('./features/<nombre>/list/...').then(m => m.<Nombre>ListComponent),
      title: '<Nombre> | SAYRU'
    },
    {
      path: 'new',
      canActivate: [roleGuard],
      data: { roles: ['Admin', 'Supervisor'] },
      loadComponent: () => import('./features/<nombre>/form/...').then(m => m.<Nombre>FormComponent),
    },
    {
      path: ':id/edit',
      canActivate: [roleGuard],
      data: { roles: ['Admin', 'Supervisor'] },
      loadComponent: () => import('./features/<nombre>/form/...').then(m => m.<Nombre>FormComponent),
    }
  ]
}
```

### 6. Navbar — `shared/components/navbar/navbar.component.html`

Añadir enlace de navegación:

```html
<li>
  <a routerLink="/<nombre-plural>" routerLinkActive="active" class="nav-link">
    <Nombre plural>
  </a>
</li>
```

---

## Convenciones obligatorias

- Todos los componentes: `standalone: true`
- Estado local con `signal()`, nunca `BehaviorSubject`
- Datos derivados con `computed()`
- Formularios con `ReactiveFormsModule` y `FormBuilder`
- Sin lógica HTTP en componentes — siempre delegar al servicio
- `@for` con `track item.id` siempre
- `@if` / `@else` en lugar de `*ngIf`
- Misma paleta de colores SCSS: `$color-primary` azul, `$color-accent` verde, `$color-gold` dorado
