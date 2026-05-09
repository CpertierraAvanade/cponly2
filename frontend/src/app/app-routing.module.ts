import { NgModule } from '@angular/core';
import { RouterModule, Routes } from '@angular/router';
import { HomeComponent } from './home.component';
import { OnlyOfficePageComponent } from './onlyoffice-page.component';

const routes: Routes = [
  { path: '', component: HomeComponent },
  { path: 'onlyoffice', component: OnlyOfficePageComponent },
  { path: '**', redirectTo: '' }
];

@NgModule({
  imports: [RouterModule.forRoot(routes)],
  exports: [RouterModule]
})
export class AppRoutingModule { }
