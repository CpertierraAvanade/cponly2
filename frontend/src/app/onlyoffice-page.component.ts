import { HttpClient } from '@angular/common/http';
import { Component, OnInit } from '@angular/core';
import { type IConfig } from '@onlyoffice/document-editor-angular';

@Component({
  selector: 'app-onlyoffice-page',
  templateUrl: './onlyoffice-page.component.html',
  standalone: false,
  styleUrl: './onlyoffice-page.component.scss'
})
export class OnlyOfficePageComponent implements OnInit {
  protected readonly apiBaseUrl = 'http://localhost:5020';
  protected readonly documentServerUrl = 'http://localhost:8083';
  protected readonly documentId = '11111111-1111-1111-1111-111111111111';

  protected config: IConfig | null = null;
  protected isLoading = true;
  protected loadError = '';
  protected runtimeError = '';
  protected editorReady = false;

  constructor(private readonly http: HttpClient) {}

  ngOnInit(): void {
    this.loadConfig();
  }

  protected readonly onDocumentReady = (): void => {
    this.editorReady = true;
    this.runtimeError = '';
  };

  protected readonly onLoadComponentError = (errorCode: number, errorDescription: string): void => {
    this.loadError = `No se pudo cargar el componente de ONLYOFFICE (${errorCode}): ${errorDescription}`;
    this.isLoading = false;
  };

  protected readonly onEditorError = (event: { data?: { errorDescription?: string } }): void => {
    this.runtimeError = event.data?.errorDescription ?? 'ONLYOFFICE devolvio un error en tiempo de ejecucion.';
  };

  protected reloadConfig(): void {
    this.loadConfig();
  }

  private loadConfig(): void {
    this.isLoading = true;
    this.editorReady = false;
    this.loadError = '';
    this.runtimeError = '';

    this.http
      .get<IConfig>(`${this.apiBaseUrl}/api/v1/onlyoffice/config/${this.documentId}`)
      .subscribe({
        next: (config) => {
          this.config = config;
          this.isLoading = false;
        },
        error: () => {
          this.config = null;
          this.isLoading = false;
          this.loadError = 'No se pudo obtener la configuracion del editor desde el backend.';
        }
      });
  }
}
