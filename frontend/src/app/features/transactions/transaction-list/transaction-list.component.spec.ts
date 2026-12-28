import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NoopAnimationsModule } from '@angular/platform-browser/animations';
import { RouterTestingModule } from '@angular/router/testing';
import { MockStore, provideMockStore } from '@ngrx/store/testing';
import { TransactionListComponent } from './transaction-list.component';
import { SharedModule } from '../../../shared/shared.module';
import { defaultTransactionQuery, initialTransactionsState, TransactionsState } from '../../../store/transactions/transactions.reducer';
import { setTransactionQuery } from '../../../store/transactions/transactions.actions';
import { Transaction } from '../../../core/models/models';

const transactions: Transaction[] = [
  {
    id: 't1', transactionId: 'TXN-2026-000001', referenceNumber: 'PAY-20261227-0001', customerReference: 'CUST-0001',
    paymentType: 'DomesticTransfer', sourceAccountReference: 'ACC-SYN-1', destinationAccountReference: 'ACC-SYN-2',
    amount: 1250.5, currency: 'USD', transactionDateUtc: '2026-12-27T09:00:00Z', paymentChannel: 'InternetBanking',
    status: 'Failed', failureReason: 'Insufficient funds in source account', processingReference: 'PROC-1',
    createdAtUtc: '2026-12-27T09:00:00Z', updatedAtUtc: '2026-12-27T09:01:00Z', openExceptionCount: 1, retryAttemptCount: 0
  },
  {
    id: 't2', transactionId: 'TXN-2026-000002', referenceNumber: 'PAY-20261227-0002', customerReference: 'CUST-0002',
    paymentType: 'BillPayment', sourceAccountReference: 'ACC-SYN-3', destinationAccountReference: 'ACC-SYN-4',
    amount: 300, currency: 'EUR', transactionDateUtc: '2026-12-27T10:00:00Z', paymentChannel: 'MobileApp',
    status: 'Completed', failureReason: null, processingReference: 'PROC-2',
    createdAtUtc: '2026-12-27T10:00:00Z', updatedAtUtc: '2026-12-27T10:01:00Z', openExceptionCount: 0, retryAttemptCount: 0
  }
];

function stateWith(overrides: Partial<TransactionsState>): Record<string, unknown> {
  return {
    app: { sidebarCollapsed: false },
    auth: { user: null, loading: false, error: null, initialized: true },
    transactions: { ...initialTransactionsState, query: { ...defaultTransactionQuery }, ...overrides }
  };
}

describe('TransactionListComponent', () => {
  let fixture: ComponentFixture<TransactionListComponent>;
  let store: MockStore;

  async function setup(overrides: Partial<TransactionsState> = {}): Promise<void> {
    await TestBed.configureTestingModule({
      imports: [SharedModule, NoopAnimationsModule, RouterTestingModule],
      declarations: [TransactionListComponent],
      providers: [provideMockStore({ initialState: stateWith(overrides) })]
    }).compileComponents();

    store = TestBed.inject(MockStore);
    spyOn(store, 'dispatch').and.callThrough();
    fixture = TestBed.createComponent(TransactionListComponent);
    fixture.detectChanges();
  }

  it('requests the first page with the default query on init', async () => {
    await setup();
    expect(store.dispatch).toHaveBeenCalledWith(setTransactionQuery({ changes: { page: 1 } }));
  });

  it('renders the transaction rows with formatted amounts and status badges', async () => {
    await setup({ items: transactions, totalCount: 2 });
    const rows = fixture.nativeElement.querySelectorAll('tbody tr');
    expect(rows.length).toBe(2);
    const text = fixture.nativeElement.textContent as string;
    expect(text).toContain('PAY-20261227-0001');
    expect(text).toContain('1,250.50 USD');
    expect(text).toContain('Failed');
    expect(text).toContain('Completed');
    expect(text).toContain('Domestic transfer');
    expect(text).toContain('Bill payment');
  });

  it('shows the loading indicator while the list is loading', async () => {
    await setup({ loading: true, items: [] });
    expect(fixture.nativeElement.textContent).toContain('Loading transactions');
    expect(fixture.nativeElement.querySelectorAll('tbody tr').length).toBe(0);
  });

  it('shows an empty state when no transaction matches the filters', async () => {
    await setup({ items: [], totalCount: 0 });
    const text = fixture.nativeElement.textContent as string;
    expect(text).toContain('No transactions found');
    expect(fixture.nativeElement.querySelectorAll('tbody tr').length).toBe(0);
  });

  it('shows an error notice with a retry button', async () => {
    await setup({ error: 'Server unavailable', items: [] });
    expect(fixture.nativeElement.textContent).toContain('Server unavailable');

    const retry = fixture.nativeElement.querySelector('.notice--error .retry-link') as HTMLButtonElement;
    retry.click();
    expect(store.dispatch).toHaveBeenCalled();
  });

  it('dispatches query changes for search, status filter, sorting and paging', async () => {
    await setup({ items: transactions, totalCount: 25 });

    const component = fixture.componentInstance;
    component.onSearch('PAY-2026');
    expect(store.dispatch).toHaveBeenCalledWith(setTransactionQuery({ changes: { search: 'PAY-2026', page: 1 } }));

    component.onFilterChange('status', { target: { value: 'Failed' } } as unknown as Event);
    expect(store.dispatch).toHaveBeenCalledWith(setTransactionQuery({ changes: { status: 'Failed', page: 1 } }));

    component.onFilterChange('currency', { target: { value: 'USD' } } as unknown as Event);
    expect(store.dispatch).toHaveBeenCalledWith(setTransactionQuery({ changes: { currency: 'USD', page: 1 } }));

    component.onSortChange({ target: { value: 'amount|asc' } } as unknown as Event);
    expect(store.dispatch).toHaveBeenCalledWith(setTransactionQuery({ changes: { sortBy: 'amount', sortOrder: 'asc', page: 1 } }));

    component.onPageChange(3);
    expect(store.dispatch).toHaveBeenCalledWith(setTransactionQuery({ changes: { page: 3 } }));

    component.onPageSizeChange(20);
    expect(store.dispatch).toHaveBeenCalledWith(setTransactionQuery({ changes: { pageSize: 20, page: 1 } }));
  });

  it('converts date filters to ISO timestamps covering the whole day', async () => {
    await setup();
    const component = fixture.componentInstance;

    component.onFilterChange('dateFrom', { target: { value: '2026-12-01' } } as unknown as Event);
    const fromCall = (store.dispatch as jasmine.Spy).calls.allArgs().find((args) => args[0].changes?.dateFrom);
    expect(fromCall).toBeTruthy();
    expect(fromCall![0].changes.dateFrom).toBe(new Date('2026-12-01T00:00:00').toISOString());

    component.onFilterChange('dateTo', { target: { value: '2026-12-31' } } as unknown as Event);
    const toCall = (store.dispatch as jasmine.Spy).calls.allArgs().find((args) => args[0].changes?.dateTo);
    expect(toCall![0].changes.dateTo).toBe(new Date('2026-12-31T23:59:59.999').toISOString());
  });

  it('clearFilters resets the query to the defaults', async () => {
    await setup();
    fixture.componentInstance.clearFilters();
    expect(store.dispatch).toHaveBeenCalledWith(setTransactionQuery({ changes: { ...defaultTransactionQuery } }));
  });
});
