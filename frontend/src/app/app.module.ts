import { NgModule } from '@angular/core';
import { provideHttpClient } from '@angular/common/http';
import { BrowserModule } from '@angular/platform-browser';
import { DocumentEditorModule } from '@onlyoffice/document-editor-angular';

import { AppRoutingModule } from './app-routing.module';
import { AppComponent } from './app.component';
import { HomeComponent } from './home.component';
import { OnlyOfficePageComponent } from './onlyoffice-page.component';

@NgModule({
  declarations: [
    AppComponent,
    HomeComponent,
    OnlyOfficePageComponent
  ],
  imports: [
    BrowserModule,
    DocumentEditorModule,
    AppRoutingModule
  ],
  providers: [provideHttpClient()],
  bootstrap: [AppComponent]
})
export class AppModule { }
