import { Component, OnDestroy, OnInit } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { MatDialog } from '@angular/material/dialog';
import { Store } from '@ngrx/store';
import { Subject } from 'rxjs';
import { takeUntil } from 'rxjs/operators';
import { AppState } from '../../../store/app/app.state';
import { selectCanOperate } from '../../../store/auth/auth.reducer';
import { ConfirmDialogComponent, ConfirmDialogData } from '../../../shared/components/confirm-dialog.component';
import { enumLabel, newIdempotencyKey } from '../../../core/utils/format';
import {
  selectRetrying,
  selectTransactionDetail,
  selectTransactionDetailError,
  selectTransactionDetailLoading
} from '../../../store/transactions/transactions.reducer';
import {
  clearTransactionDetail,
  loadTransaction,
  retryTransaction
} from '../../../store/transactions/transactions.actions';

/** Transaction detail: payment information, lifecycle timeline, linked exceptions and simulated retries. */
@Component({
  selector: 'app-transaction-detail',
  templateUrl: './transaction-detail.component.html',
  styleUrls: ['./transaction-detail.component.scss']
})
export class TransactionDetailComponent implements OnInit, OnDestroy {
  readonly detail$ = this.store.select(selectTransactionDetail);
  readonly loading$ = this.store.select(selectTransactionDetailLoading);
  readonly error$ = this.store.select(selectTransactionDetailError);
  readonly retrying$ = this.store.select(selectRetrying);
  readonly canOperate$ = this.store.select(selectCanOperate);

  readonly enumLabel = enumLabel;
  transactionId = '';
  private readonly destroy$ = new Subject<void>();

  constructor(
    private readonly store: Store<AppState>,
    private readonly route: ActivatedRoute,
    private readonly dialog: MatDialog
  ) {}

  ngOnInit(): void {
    this.route.paramMap.pipe(takeUntil(this.destroy$)).subscribe((params) => {
      this.transactionId = params.get('id') ?? '';
      this.store.dispatch(loadTransaction({ id: this.transactionId }));
    });
  }

  reload(): void {
    this.store.dispatch(loadTransaction({ id: this.transactionId }));
  }

  confirmRetry(reference: string, retriesRemaining: number): void {
    const data: ConfirmDialogData = {
      title: 'Retry failed payment (simulated)',
      message:
        `This runs a SIMULATED retry for payment ${reference}. No real payment is sent to any bank or payment gateway. ` +
        `The outcome is deterministic and you have ${retriesRemaining} retr${retriesRemaining === 1 ? 'y' : 'ies'} left. Continue?`,
      confirmLabel: 'Run simulated retry'
    };

    this.dialog
      .open(ConfirmDialogComponent, { data, width: '480px', autoFocus: false })
      .afterClosed()
      .pipe(takeUntil(this.destroy$))
      .subscribe((confirmed) => {
        if (confirmed) {
          // A fresh idempotency key is created for each confirmed retry action. If the browser retries the
          // same request, the key stays the same and the API returns the original result.
          this.store.dispatch(retryTransaction({ id: this.transactionId, idempotencyKey: newIdempotencyKey() }));
        }
      });
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
    this.store.dispatch(clearTransactionDetail());
  }
}
