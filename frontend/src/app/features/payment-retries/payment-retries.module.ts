import { NgModule } from '@angular/core';
import { RouterModule, Routes } from '@angular/router';
import { SharedModule } from '../../shared/shared.module';
import { PaymentRetriesComponent } from './payment-retries.component';

const routes: Routes = [{ path: '', component: PaymentRetriesComponent }];

@NgModule({
  declarations: [PaymentRetriesComponent],
  imports: [SharedModule, RouterModule.forChild(routes)]
})
export class PaymentRetriesModule {}
