import { NgModule } from '@angular/core';
import { RouterModule, Routes } from '@angular/router';
import { StoreModule } from '@ngrx/store';
import { EffectsModule } from '@ngrx/effects';
import { SharedModule } from '../../shared/shared.module';
import { transactionsReducer } from '../../store/transactions/transactions.reducer';
import { TransactionsEffects } from '../../store/transactions/transactions.effects';
import { TransactionListComponent } from './transaction-list/transaction-list.component';
import { TransactionDetailComponent } from './transaction-detail/transaction-detail.component';

const routes: Routes = [
  { path: '', component: TransactionListComponent },
  { path: ':id', component: TransactionDetailComponent }
];

@NgModule({
  declarations: [TransactionListComponent, TransactionDetailComponent],
  imports: [
    SharedModule,
    RouterModule.forChild(routes),
    StoreModule.forFeature('transactions', transactionsReducer),
    EffectsModule.forFeature([TransactionsEffects])
  ]
})
export class TransactionsModule {}
