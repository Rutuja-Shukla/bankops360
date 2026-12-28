import { NgModule } from '@angular/core';
import { RouterModule, Routes } from '@angular/router';
import { SharedModule } from '../../shared/shared.module';
import { ReconciliationComponent } from './reconciliation.component';
import { ReconciliationDetailDialogComponent } from './reconciliation-detail-dialog.component';
import { ReconciliationResolveDialogComponent } from './reconciliation-resolve-dialog.component';

const routes: Routes = [{ path: '', component: ReconciliationComponent }];

@NgModule({
  declarations: [ReconciliationComponent, ReconciliationDetailDialogComponent, ReconciliationResolveDialogComponent],
  imports: [SharedModule, RouterModule.forChild(routes)]
})
export class ReconciliationModule {}
