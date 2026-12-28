import { NgModule } from '@angular/core';
import { RouterModule, Routes } from '@angular/router';
import { StoreModule } from '@ngrx/store';
import { EffectsModule } from '@ngrx/effects';
import { SharedModule } from '../../shared/shared.module';
import { exceptionsReducer } from '../../store/exceptions/exceptions.reducer';
import { ExceptionsEffects } from '../../store/exceptions/exceptions.effects';
import { ExceptionListComponent } from './exception-list/exception-list.component';
import { ExceptionDetailComponent } from './exception-detail/exception-detail.component';
import { ExceptionCreateDialogComponent } from './exception-create-dialog/exception-create-dialog.component';

const routes: Routes = [
  { path: '', component: ExceptionListComponent },
  { path: ':id', component: ExceptionDetailComponent }
];

@NgModule({
  declarations: [ExceptionListComponent, ExceptionDetailComponent, ExceptionCreateDialogComponent],
  imports: [
    SharedModule,
    RouterModule.forChild(routes),
    StoreModule.forFeature('exceptions', exceptionsReducer),
    EffectsModule.forFeature([ExceptionsEffects])
  ]
})
export class ExceptionsModule {}
