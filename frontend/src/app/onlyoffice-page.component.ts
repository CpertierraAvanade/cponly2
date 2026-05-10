import { HttpClient } from '@angular/common/http';
import { Component, OnInit } from '@angular/core';
import { type IConfig } from '@onlyoffice/document-editor-angular';
import { forkJoin, of } from 'rxjs';

@Component({
  selector: 'app-onlyoffice-page',
  templateUrl: './onlyoffice-page.component.html',
  standalone: false,
  styleUrl: './onlyoffice-page.component.scss'
})
export class OnlyOfficePageComponent implements OnInit {
  protected readonly apiBaseUrl = 'http://localhost:5020';
  protected readonly documentServerUrl = 'http://localhost:8083';
  protected readonly apiUser = 'angular-ui';

  protected config: IConfig | null = null;
  protected documents: DocumentSummary[] = [];
  protected versions: DocumentVersion[] = [];
  protected history: DocumentHistoryEntry[] = [];
  protected selectedDocument: DocumentSummary | null = null;
  protected isLoading = false;
  protected isCatalogLoading = true;
  protected isMetadataLoading = false;
  protected isUploadingDocument = false;
  protected isUploadingVersion = false;
  protected isSaving = false;
  protected loadError = '';
  protected catalogError = '';
  protected actionError = '';
  protected actionMessage = '';
  protected runtimeError = '';
  protected editorReady = false;

  constructor(private readonly http: HttpClient) {}

  ngOnInit(): void {
    this.refreshCatalog();
  }

  protected get activeDocuments(): DocumentSummary[] {
    return this.documents.filter((document) => !document.isDeleted);
  }

  protected get deletedDocuments(): DocumentSummary[] {
    return this.documents.filter((document) => document.isDeleted);
  }

  protected get selectedDocumentId(): string {
    return this.selectedDocument?.id ?? 'Sin seleccion';
  }

  protected get selectedDocumentVersion(): number | null {
    return this.selectedDocument?.currentVersionNumber ?? null;
  }

  protected get hasEditor(): boolean {
    return !!this.selectedDocument && !this.selectedDocument.isDeleted;
  }

  protected readonly onDocumentReady = (): void => {
    this.editorReady = true;
    this.runtimeError = '';
  };

  protected readonly onDocumentStateChange = (event: { data?: boolean }): void => {
    if (event.data === false) {
      this.isSaving = false;
      this.actionMessage = 'Los cambios del editor ya se han sincronizado con el backend.';
      this.refreshCatalog(this.selectedDocument?.id);
    }
  };

  protected readonly onLoadComponentError = (errorCode: number, errorDescription: string): void => {
    this.loadError = `No se pudo cargar el componente de ONLYOFFICE (${errorCode}): ${errorDescription}`;
    this.isLoading = false;
  };

  protected readonly onEditorError = (event: { data?: { errorDescription?: string } }): void => {
    this.runtimeError = event.data?.errorDescription ?? 'ONLYOFFICE devolvio un error en tiempo de ejecucion.';
  };

  protected refreshCatalog(preferredDocumentId?: string): void {
    this.isCatalogLoading = true;
    this.catalogError = '';

    this.http
      .get<DocumentSummary[]>(`${this.apiBaseUrl}/api/v1/documents?includeDeleted=true`)
      .subscribe({
        next: (documents) => {
          this.documents = documents;
          this.isCatalogLoading = false;
          this.syncSelection(preferredDocumentId);
        },
        error: () => {
          this.isCatalogLoading = false;
          this.catalogError = 'No se pudo cargar el catalogo de documentos del backend.';
        }
      });
  }

  protected selectDocument(document: DocumentSummary): void {
    this.selectedDocument = document;
    this.loadSelectedDocumentData();
  }

  protected reloadSelection(): void {
    if (!this.selectedDocument) {
      this.refreshCatalog();
      return;
    }

    this.loadSelectedDocumentData();
  }

  protected createNewDocument(): void {
    const proposedName = globalThis.prompt('Nombre del nuevo fichero', 'nuevo-documento.docx')?.trim();
    if (!proposedName) {
      return;
    }

    this.actionError = '';
    this.actionMessage = '';
    this.http
      .post<DocumentDetails>(`${this.apiBaseUrl}/api/v1/documents`, { name: proposedName, user: this.apiUser })
      .subscribe({
        next: (document) => {
          this.actionMessage = `Se ha creado ${document.name}.`;
          this.refreshCatalog(document.id);
        },
        error: () => {
          this.actionError = 'No se pudo crear el nuevo fichero.';
        }
      });
  }

  protected saveSelectedDocument(): void {
    if (!this.selectedDocument || this.selectedDocument.isDeleted) {
      return;
    }

    const editor = this.getEditorInstance();
    if (!editor) {
      this.actionError = 'El editor no esta listo para guardar.';
      return;
    }

    this.actionError = '';
    this.actionMessage = 'Solicitando guardado al editor...';
    this.isSaving = true;
    editor.serviceCommand('forcesave', true);
  }

  protected saveSelectedDocumentAs(): void {
    if (!this.selectedDocument || this.selectedDocument.isDeleted) {
      return;
    }

    const defaultName = this.buildCopyName(this.selectedDocument.name);
    const proposedName = globalThis.prompt('Nombre para Guardar como', defaultName)?.trim();
    if (!proposedName) {
      return;
    }

    this.actionError = '';
    this.actionMessage = '';
    this.http
      .post<DocumentDetails>(`${this.apiBaseUrl}/api/v1/documents/${this.selectedDocument.id}/duplicate`, { name: proposedName, user: this.apiUser })
      .subscribe({
        next: (document) => {
          this.actionMessage = `Se ha creado la copia ${document.name}.`;
          this.refreshCatalog(document.id);
        },
        error: () => {
          this.actionError = 'No se pudo completar Guardar como.';
        }
      });
  }

  protected deleteSelectedDocument(): void {
    if (!this.selectedDocument || this.selectedDocument.isDeleted) {
      return;
    }

    this.actionError = '';
    this.http
      .delete(`${this.apiBaseUrl}/api/v1/documents/${this.selectedDocument.id}?user=${encodeURIComponent(this.apiUser)}`)
      .subscribe({
        next: () => this.refreshCatalog(this.selectedDocument?.id),
        error: () => {
          this.actionError = 'No se pudo mover el documento a la papelera.';
        }
      });
  }

  protected restoreSelectedDocument(): void {
    if (!this.selectedDocument?.isDeleted) {
      return;
    }

    this.actionError = '';
    this.http
      .post(`${this.apiBaseUrl}/api/v1/documents/${this.selectedDocument.id}/restore`, { user: this.apiUser })
      .subscribe({
        next: () => this.refreshCatalog(this.selectedDocument?.id),
        error: () => {
          this.actionError = 'No se pudo restaurar el documento desde la papelera.';
        }
      });
  }

  protected restoreVersion(versionNumber: number): void {
    if (!this.selectedDocument) {
      return;
    }

    this.actionError = '';
    this.http
      .post(`${this.apiBaseUrl}/api/v1/documents/${this.selectedDocument.id}/versions/${versionNumber}/restore`, { user: this.apiUser })
      .subscribe({
        next: () => this.refreshCatalog(this.selectedDocument?.id),
        error: () => {
          this.actionError = 'No se pudo restaurar la version seleccionada.';
        }
      });
  }

  protected uploadDocument(fileInput: HTMLInputElement): void {
    const file = fileInput.files?.item(0);
    if (!file) {
      this.actionError = 'Selecciona un archivo antes de subirlo.';
      return;
    }

    this.isUploadingDocument = true;
    this.actionError = '';
    this.actionMessage = '';

    const formData = new FormData();
    formData.append('file', file, file.name);
    formData.append('user', this.apiUser);

    this.http
      .post<DocumentDetails>(`${this.apiBaseUrl}/api/v1/documents/upload`, formData)
      .subscribe({
        next: (document) => {
          this.isUploadingDocument = false;
          fileInput.value = '';
          this.refreshCatalog(document.id);
        },
        error: () => {
          this.isUploadingDocument = false;
          this.actionError = 'No se pudo subir el documento al backend.';
        }
      });
  }

  protected uploadVersion(fileInput: HTMLInputElement): void {
    const file = fileInput.files?.item(0);
    if (!file || !this.selectedDocument || this.selectedDocument.isDeleted) {
      this.actionError = 'Selecciona un documento activo y el archivo de la nueva version.';
      return;
    }

    this.isUploadingVersion = true;
    this.actionError = '';
    this.actionMessage = '';

    const formData = new FormData();
    formData.append('file', file, file.name);
    formData.append('user', this.apiUser);

    this.http
      .post<DocumentVersion>(`${this.apiBaseUrl}/api/v1/documents/${this.selectedDocument.id}/versions/upload`, formData)
      .subscribe({
        next: () => {
          this.isUploadingVersion = false;
          fileInput.value = '';
          this.refreshCatalog(this.selectedDocument?.id ?? undefined);
        },
        error: () => {
          this.isUploadingVersion = false;
          this.actionError = 'No se pudo subir la nueva version del documento.';
        }
      });
  }

  protected trackByDocument(_: number, document: DocumentSummary): string {
    return document.id;
  }

  protected trackByVersion(_: number, version: DocumentVersion): number {
    return version.versionNumber;
  }

  protected trackByHistory(_: number, entry: DocumentHistoryEntry): string {
    return entry.id;
  }

  private syncSelection(preferredDocumentId?: string): void {
    const selectedId = preferredDocumentId ?? this.selectedDocument?.id;
    const preferredSelection = selectedId
      ? this.documents.find((document) => document.id === selectedId) ?? null
      : null;
    const nextSelection = preferredSelection
      ?? this.activeDocuments[0]
      ?? this.deletedDocuments[0]
      ?? null;

    this.selectedDocument = nextSelection;

    if (!nextSelection) {
      this.config = null;
      this.versions = [];
      this.history = [];
      this.isLoading = false;
      this.editorReady = false;
      return;
    }

    this.loadSelectedDocumentData();
  }

  private loadSelectedDocumentData(): void {
    if (!this.selectedDocument) {
      return;
    }

    const selectedDocumentId = this.selectedDocument.id;

    this.isMetadataLoading = true;
    this.isLoading = !this.selectedDocument.isDeleted;
    this.editorReady = false;
    this.loadError = '';
    this.runtimeError = '';
    this.actionError = '';
    this.actionMessage = '';
    this.config = null;

    forkJoin({
      versions: this.http.get<DocumentVersion[]>(`${this.apiBaseUrl}/api/v1/documents/${selectedDocumentId}/versions`),
      history: this.http.get<DocumentHistoryEntry[]>(`${this.apiBaseUrl}/api/v1/documents/${selectedDocumentId}/history`),
      config: this.selectedDocument.isDeleted
        ? of<IConfig | null>(null)
        : this.http.get<IConfig>(`${this.apiBaseUrl}/api/v1/onlyoffice/config/${selectedDocumentId}`)
    })
      .subscribe({
        next: ({ versions, history, config }) => {
          if (this.selectedDocument?.id !== selectedDocumentId) {
            return;
          }

          this.versions = versions;
          this.history = history;
          this.config = config ? this.decorateConfig(config) : null;
          this.isMetadataLoading = false;
          this.isLoading = false;
        },
        error: () => {
          if (this.selectedDocument?.id !== selectedDocumentId) {
            return;
          }

          this.config = null;
          this.versions = [];
          this.history = [];
          this.isMetadataLoading = false;
          this.isLoading = false;
          this.loadError = 'No se pudo obtener la informacion del documento desde el backend.';
        }
      });
  }

  private decorateConfig(config: IConfig): IConfig {
    if (!config.document) {
      return config;
    }

    const decoratedConfig: IConfig = {
      ...config,
      document: {
        fileType: config.document.fileType,
        key: config.document.key,
        title: config.document.title,
        url: config.document.url,
        info: config.document.info,
        referenceData: config.document.referenceData,
        permissions: {
          ...config.document?.permissions,
          copy: true,
          download: true,
          edit: true,
          print: true,
          review: true
        }
      },
      editorConfig: {
        ...config.editorConfig,
        createUrl: '/onlyoffice',
        customization: {
          ...config.editorConfig?.customization,
          autosave: true,
          forcesave: true
        }
      },
      events: {
        ...config.events,
        onRequestCreateNew: () => this.createNewDocument(),
        onRequestSaveAs: () => this.saveSelectedDocumentAs()
      }
    };

    return decoratedConfig;
  }

  private getEditorInstance(): OnlyOfficeEditorInstance | null {
    const editorId = `docxEditor-${this.selectedDocumentId}`;
    return (globalThis as { DocEditor?: { instances?: Record<string, OnlyOfficeEditorInstance | undefined> } }).DocEditor?.instances?.[editorId] ?? null;
  }

  private buildCopyName(fileName: string): string {
    const dotIndex = fileName.lastIndexOf('.');
    if (dotIndex <= 0) {
      return `${fileName}-copia`;
    }

    return `${fileName.slice(0, dotIndex)}-copia${fileName.slice(dotIndex)}`;
  }
}

interface DocumentSummary {
  id: string;
  name: string;
  currentVersionNumber: number;
  isDeleted: boolean;
  createdAtUtc: string;
  updatedAtUtc: string;
}

interface DocumentDetails extends DocumentSummary {
  versions: DocumentVersion[];
  history: DocumentHistoryEntry[];
}

interface DocumentVersion {
  versionNumber: number;
  fileName: string;
  sizeInBytes: number;
  source: string;
  createdBy: string;
  createdAtUtc: string;
}

interface DocumentHistoryEntry {
  id: string;
  type: string;
  versionNumber: number;
  user: string;
  details: string;
  occurredAtUtc: string;
}

interface OnlyOfficeEditorInstance {
  downloadAs(data?: unknown): void;
  serviceCommand(command: string, data?: unknown): void;
}
