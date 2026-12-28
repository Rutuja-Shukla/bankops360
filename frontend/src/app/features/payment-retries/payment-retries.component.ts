import { Component, OnDestroy, OnInit } from '@angular/core';
import { MatDialog } from '@angular/material/dialog';
import { Subject } from 'rxjs';
import { takeUntil } from 'rxjs/operators';
import { TransactionService } from '../../core/services/api-services';
import { NotificationService } from '../../core/services/notification.service';
import { ConfirmDialogComponent, ConfirmDialogData } from '../../shared/components/confirm-dialog.component';
import { MAX_RETRY_ATTEMPTS, RetryAttempt, Transaction } from '../../core/models/models';
import { enumLabel, newIdempotencyKey } from '../../core/utils/format';

/** Payment retry management: eligible failed payments (retry action) and the retry attempt history. */
@Component({
  selector: 'app-payment-retries',
  templateUrl: './payment-retries.component.html',
  styleUrls: ['./payment-retries.component.scss']
})
export class PaymentRetriesComponent implements OnInit, OnDestroy {
  readonly maxRetries = MAX_RETRY_ATTEMPTS;
  readonly enumLabel = enumLabel;

  eligible: Transaction[] = [];
  eligibleLoading = false;
  retryingId: string | null = null;

  attempts: RetryAttempt[] = [];
  totalAttempts = 0;
  attemptsLoading = false;
  attemptsError: string | null = null;

  search = '';
  status: '' | 'Failed' | 'Succeeded' = '';
  page = 1;
  pageSize = 10;

  private readonly destroy$ = new Subject<void>();

  constructor(
    private readonly transactionService: TransactionService,
    private readonly dialog: MatDialog,
    private readonly notifications: NotificationService
  ) {}

  ngOnInit(): void {
    this.loadEligible();
    this.loadAttempts();
  }

  loadEligible(): void {
    this.eligibleLoading = true;
    this.transactionService
      .getTransactions({ page: 1, pageSize: 100, status: 'Failed', sortBy: 'transactionDate', sortOrder: 'desc' })
      .pipe(takeUntil(this.destroy$))
      .subscribe({
        next: (result) => {
          this.eligible = result.items.filter((tx) => tx.retryAttemptCount < MAX_RETRY_ATTEMPTS).slice(0, 10);
          this.eligibleLoading = false;
        },
        error: () => {
          this.eligible = [];
          this.eligibleLoading = false;
        }
      });
  }

  loadAttempts(): void {
    this.attemptsLoading = true;
    this.attemptsError = null;
    this.transactionService
      .getRetries({ page: this.page, pageSize: this.pageSize, status: this.status || undefined, search: this.search.trim() || undefined })
      .pipe(takeUntil(this.destroy$))
      .subscribe({
        next: (result) => {
          this.attempts = result.items;
          this.totalAttempts = result.totalCount;
          this.attemptsLoading = false;
        },
        error: () => {
          this.attemptsLoading = false;
          this.attemptsError = 'Could not load retry attempts.';
        }
      });
  }

  refresh(): void {
    this.loadEligible();
    this.loadAttempts();
  }

  onSearch(search: string): void {
    this.search = search;
    this.page = 1;
    this.loadAttempts();
  }

  onStatusChange(event: Event): void {
    this.status = (event.target as HTMLSelectElement).value as '' | 'Failed' | 'Succeeded';
    this.page = 1;
    this.loadAttempts();
  }

  onPageChange(page: number): void {
    this.page = page;
    this.loadAttempts();
  }

  onPageSizeChange(pageSize: number): void {
    this.pageSize = pageSize;
    this.page = 1;
    this.loadAttempts();
  }

  confirmRetry(tx: Transaction): void {
    const remaining = MAX_RETRY_ATTEMPTS - tx.retryAttemptCount;
    const data: ConfirmDialogData = {
      title: 'Retry failed payment (simulated)',
      message:
        `Run a SIMULATED retry for ${tx.referenceNumber} (${tx.amount.toFixed(2)} ${tx.currency})? ` +
        `This is attempt ${tx.retryAttemptCount + 1} of ${MAX_RETRY_ATTEMPTS}. No real payment is initiated.`,
      confirmLabel: 'Run simulated retry'
    };

    this.dialog
      .open(ConfirmDialogComponent, { data, width: '480px', autoFocus: false })
      .afterClosed()
      .pipe(takeUntil(this.destroy$))
      .subscribe((confirmed) => {
        if (confirmed) {
          this.retry(tx, remaining);
        }
      });
  }

  private retry(tx: Transaction, remaining: number): void {
    this.retryingId = tx.id;
    // One idempotency key per confirmed user action prevents duplicate retries if the request is repeated.
    this.transactionService.retry(tx.id, newIdempotencyKey()).subscribe({
      next: (result) => {
        this.retryingId = null;
        if (result.idempotentReplay) {
          this.notifications.info(result.message);
        } else if (result.succeeded) {
          this.notifications.success(`Simulated retry succeeded for ${tx.referenceNumber}. The payment is now Completed.`);
        } else {
          this.notifications.info(`Simulated retry failed for ${tx.referenceNumber}. ${remaining - 1} retr${remaining - 1 === 1 ? 'y' : 'ies'} remaining.`);
        }
        this.loadEligible();
        this.loadAttempts();
      },
      error: () => {
        this.retryingId = null;
        this.loadEligible();
        this.loadAttempts();
      }
    });
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }
}
