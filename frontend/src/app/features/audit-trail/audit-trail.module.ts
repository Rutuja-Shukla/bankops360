import { NgModule } from '@angular/core';
import { RouterModule, Routes } from '@angular/router';
import { SharedModule } from '../../shared/shared.module';
import { AuditTrailComponent } from './audit-trail.component';
import { AuditDetailDialogComponent } from './audit-detail-dialog.component';

const routes: Routes = [{ path: '', component: AuditTrailComponent }];

@NgModule({
  declarations: [AuditTrailComponent, AuditDetailDialogComponent],
  imports: [SharedModule, RouterModule.forChild(routes)]
})
export class AuditTrailModule {}
