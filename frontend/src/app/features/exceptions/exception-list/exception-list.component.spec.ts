import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NoopAnimationsModule } from '@angular/platform-browser/animations';
import { RouterTestingModule } from '@angular/router/testing';
import { MatDialog } from '@angular/material/dialog';
import { MockStore, provideMockStore } from '@ngrx/store/testing';
import { ExceptionListComponent } from './exception-list.component';
import { SharedModule } from '../../../shared/shared.module';
import { defaultExceptionQuery, ExceptionsState, initialExceptionsState } from '../../../store/exceptions/exceptions.reducer';
import { setExceptionQuery } from '../../../store/exceptions/exceptions.actions';
import { ExceptionItem, UserInfo } from '../../../core/models/models';

const exception: ExceptionItem = {
  id: 'e1', exceptionCode: 'EXC-2026-0001', transactionId: 't1', transactionReference: 'PAY-20261227-0001',
  paymentType: 'DomesticTransfer', transactionAmount: 1250.5, transactionCurrency: 'USD', transactionStatus: 'Failed',
  category: 'InsufficientFunds', severity: 'Critical', description: 'Payment failed: insufficient funds.',
  rootCause: 'Insufficient funds in source account', assignedAnalystId: 'u1', assignedAnalystName: 'Priya Sharma',
  status: 'Investigating', resolutionReason: null, resolutionNotes: null,
  createdAtUtc: '2026-12-27T10:00:00Z', updatedAtUtc: '2026-12-27T11:00:00Z', resolvedAtUtc: null, noteCount: 1
};

const analyst: UserInfo = { id: 'u1', email: 'analyst@bankops360.demo', fullName: 'Priya Sharma', roles: ['OperationsAnalyst'] };
const auditor: UserInfo = { id: 'u2', email: 'auditor@bankops360.demo', fullName: 'Sofia Alvarez', roles: ['Auditor'] };

function stateWith(user: UserInfo | null, overrides: Partial<ExceptionsState> = {}): Record<string, unknown> {
  return {
    app: { sidebarCollapsed: false },
    auth: { user, loading: false, error: null, initialized: true },
    exceptions: { ...initialExceptionsState, query: { ...defaultExceptionQuery }, ...overrides }
  };
}

describe('ExceptionListComponent', () => {
  let fixture: ComponentFixture<ExceptionListComponent>;
  let store: MockStore;

  async function setup(user: UserInfo | null, overrides: Partial<ExceptionsState> = {}): Promise<void> {
    await TestBed.configureTestingModule({
      imports: [SharedModule, NoopAnimationsModule, RouterTestingModule],
      declarations: [ExceptionListComponent],
      providers: [provideMockStore({ initialState: stateWith(user, overrides) })]
    }).compileComponents();

    store = TestBed.inject(MockStore);
    spyOn(store, 'dispatch').and.callThrough();
    fixture = TestBed.createComponent(ExceptionListComponent);
    fixture.detectChanges();
  }

  it('renders exception rows for an analyst', async () => {
    await setup(analyst, { items: [exception], totalCount: 1 });
    const text = fixture.nativeElement.textContent as string;
    expect(text).toContain('EXC-2026-0001');
    expect(text).toContain('PAY-20261227-0001');
    expect(text).toContain('Insufficient funds');
    expect(text).toContain('Critical');
    expect(text).toContain('Investigating');
    expect(text).toContain('Priya Sharma');
    expect(fixture.nativeElement.querySelectorAll('tbody tr').length).toBe(1);
  });

  it('shows the "Open exception" action to an operations analyst', async () => {
    await setup(analyst, { items: [exception], totalCount: 1 });
    const buttons = Array.from(fixture.nativeElement.querySelectorAll('button')) as HTMLButtonElement[];
    const openButton = buttons.find((b) => b.textContent?.includes('Open exception'));
    expect(openButton).toBeTruthy();

    const dialog = TestBed.inject(MatDialog);
    const openSpy = spyOn(dialog, 'open');
    openButton?.click();
    expect(openSpy).toHaveBeenCalled();
  });

  it('hides workflow actions and shows a read-only notice for an auditor', async () => {
    await setup(auditor, { items: [exception], totalCount: 1 });
    const text = fixture.nativeElement.textContent as string;
    expect(text).toContain('read-only access');
    const buttons = Array.from(fixture.nativeElement.querySelectorAll('button')) as HTMLButtonElement[];
    expect(buttons.some((b) => b.textContent?.includes('Open exception'))).toBeFalse();
  });

  it('shows a loading indicator while loading', async () => {
    await setup(analyst, { loading: true, items: [] });
    expect(fixture.nativeElement.textContent).toContain('Loading exceptions');
    expect(fixture.nativeElement.querySelectorAll('tbody tr').length).toBe(0);
  });

  it('shows an empty state when no exception matches', async () => {
    await setup(analyst, { items: [], totalCount: 0 });
    expect(fixture.nativeElement.textContent).toContain('No exceptions found');
  });

  it('shows an error notice when loading fails', async () => {
    await setup(analyst, { error: 'Could not load exceptions.', items: [] });
    expect(fixture.nativeElement.textContent).toContain('Could not load exceptions.');
  });

  it('dispatches filter changes to the store', async () => {
    await setup(analyst, { items: [exception], totalCount: 25 });
    const component = fixture.componentInstance;

    component.onSearch('EXC-2026');
    expect(store.dispatch).toHaveBeenCalledWith(setExceptionQuery({ changes: { search: 'EXC-2026', page: 1 } }));

    component.onFilter('severity', { target: { value: 'Critical' } } as unknown as Event);
    expect(store.dispatch).toHaveBeenCalledWith(setExceptionQuery({ changes: { severity: 'Critical', page: 1 } }));

    component.onFilter('scope', { target: { value: 'open' } } as unknown as Event);
    expect(store.dispatch).toHaveBeenCalledWith(setExceptionQuery({ changes: { openOnly: true, page: 1 } }));

    component.onFilter('category', { target: { value: 'ComplianceReview' } } as unknown as Event);
    expect(store.dispatch).toHaveBeenCalledWith(setExceptionQuery({ changes: { category: 'ComplianceReview', page: 1 } }));

    component.onSortChange({ target: { value: 'severity|asc' } } as unknown as Event);
    expect(store.dispatch).toHaveBeenCalledWith(setExceptionQuery({ changes: { sortBy: 'severity', sortOrder: 'asc', page: 1 } }));

    component.onPageChange(2);
    expect(store.dispatch).toHaveBeenCalledWith(setExceptionQuery({ changes: { page: 2 } }));

    component.clearFilters();
    expect(store.dispatch).toHaveBeenCalledWith(setExceptionQuery({ changes: { ...defaultExceptionQuery } }));
  });
});
