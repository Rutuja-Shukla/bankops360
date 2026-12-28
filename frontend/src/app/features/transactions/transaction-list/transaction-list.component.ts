import { Component, OnDestroy, OnInit } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { Store } from '@ngrx/store';
import { Subject } from 'rxjs';
import { takeUntil } from 'rxjs/operators';
import { AppState } from '../../../store/app/app.state';
import {
  CURRENCIES,
  PAYMENT_STATUSES,
  PAYMENT_TYPES,
  PaymentStatus,
  PaymentType,
  Transaction,
  TransactionQuery
} from '../../../core/models/models';
import { enumLabel } from '../../../core/utils/format';
import {
  defaultTransactionQuery,
  selectTransactionQuery,
  selectTransactions,
  selectTransactionsError,
  selectTransactionsLoading,
  selectTransactionsTotal
} from '../../../store/transactions/transactions.reducer';
import { loadTransactions, setTransactionQuery } from '../../../store/transactions/transactions.actions';

/** Transaction management screen: server-side search, filtering, sorting and pagination. */
@Component({
  selector: 'app-transaction-list',
  templateUrl: './transaction-list.component.html',
  styleUrls: ['./transaction-list.component.scss']
})
export class TransactionListComponent implements OnInit, OnDestroy {
  readonly items$ = this.store.select(selectTransactions);
  readonly total$ = this.store.select(selectTransactionsTotal);
  readonly loading$ = this.store.select(selectTransactionsLoading);
  readonly error$ = this.store.select(selectTransactionsError);
  readonly query$ = this.store.select(selectTransactionQuery);

  readonly statuses = PAYMENT_STATUSES;
  readonly paymentTypes = PAYMENT_TYPES;
  readonly currencies = CURRENCIES;
  readonly enumLabel = enumLabel;
  readonly pageSizes = [10, 20, 50];
  readonly sortOptions = [
    { value: 'transactionDate', label: 'Transaction date' },
    { value: 'amount', label: 'Amount' },
    { value: 'createdAt', label: 'Created date' },
    { value: 'status', label: 'Status' }
  ];

  private readonly destroy$ = new Subject<void>();

  constructor(private readonly store: Store<AppState>, private readonly route: ActivatedRoute, private readonly router: Router) {}

  ngOnInit(): void {
    // Deep links such as /transactions?status=Failed are applied once; the NgRx effect then loads the data.
    this.route.queryParamMap.pipe(takeUntil(this.destroy$)).subscribe((params) => {
      const changes: Partial<TransactionQuery> = {};
      const status = params.get('status');
      if (status && (this.statuses as string[]).includes(status)) {
        changes.status = status as PaymentStatus;
      }
      const type = params.get('paymentType');
      if (type && (this.paymentTypes as string[]).includes(type)) {
        changes.paymentType = type as PaymentType;
      }
      const search = params.get('search');
      if (search) {
        changes.search = search;
      }
      this.store.dispatch(setTransactionQuery({ changes: { ...changes, page: 1 } }));
    });
  }

  onSearch(search: string): void {
    this.store.dispatch(setTransactionQuery({ changes: { search, page: 1 } }));
  }

  onFilterChange(field: keyof TransactionQuery, event: Event): void {
    const value = (event.target as HTMLSelectElement | HTMLInputElement).value;
    const changes: Partial<TransactionQuery> = { page: 1 };
    if (field === 'dateFrom' && value) {
      changes.dateFrom = new Date(`${value}T00:00:00`).toISOString();
    } else if (field === 'dateTo' && value) {
      changes.dateTo = new Date(`${value}T23:59:59.999`).toISOString();
    } else if (field === 'status') {
      changes.status = value as PaymentStatus | '';
    } else if (field === 'paymentType') {
      changes.paymentType = value as PaymentType | '';
    } else {
      (changes as Record<string, unknown>)[field as string] = value;
    }
    this.store.dispatch(setTransactionQuery({ changes }));
  }

  onSortChange(event: Event): void {
    const value = (event.target as HTMLSelectElement).value;
    const [sortBy, sortOrder] = value.split('|');
    this.store.dispatch(setTransactionQuery({ changes: { sortBy, sortOrder: sortOrder as 'asc' | 'desc', page: 1 } }));
  }

  clearFilters(): void {
    this.store.dispatch(setTransactionQuery({ changes: { ...defaultTransactionQuery } }));
  }

  onPageChange(page: number): void {
    this.store.dispatch(setTransactionQuery({ changes: { page } }));
  }

  onPageSizeChange(pageSize: number): void {
    this.store.dispatch(setTransactionQuery({ changes: { pageSize, page: 1 } }));
  }

  reload(): void {
    this.store.dispatch(loadTransactions());
  }

  view(transaction: Transaction): void {
    this.router.navigate(['/transactions', transaction.id]);
  }

  dateInputValue(iso: string | undefined): string {
    return iso ? iso.slice(0, 10) : '';
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }
}
