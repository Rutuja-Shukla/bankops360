import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NoopAnimationsModule } from '@angular/platform-browser/animations';
import { RouterTestingModule } from '@angular/router/testing';
import { MockStore, provideMockStore } from '@ngrx/store/testing';
import { DashboardComponent } from './dashboard.component';
import { SharedModule } from '../../shared/shared.module';
import { initialDashboardState } from '../../store/dashboard/dashboard.reducer';
import { loadDashboard } from '../../store/dashboard/dashboard.actions';
import { DashboardSummary } from '../../core/models/models';
import { DashboardState as StoreDashboardState } from '../../store/dashboard/dashboard.reducer';
import { StatCardComponent } from '../../shared/components/stat-card.component';

const summary: DashboardSummary = {
  totalTransactions: 120,
  totalTransactionValue: 500000,
  completedTransactions: 64,
  pendingTransactions: 12,
  failedTransactions: 20,
  underReviewTransactions: 12,
  reversedTransactions: 12,
  openExceptions: 10,
  resolvedExceptions: 8,
  reconciliationDiscrepancies: 8,
  unresolvedReconciliationDiscrepancies: 6,
  paymentSuccessRate: 53.3,
  generatedAtUtc: '2026-12-28T10:00:00Z',
  recentFailedPayments: [
    { id: 't1', transactionId: 'TXN-1', referenceNumber: 'PAY-FAIL-0001', paymentType: 'DomesticTransfer', amount: 1250, currency: 'USD', failureReason: 'Insufficient funds in source account', transactionDateUtc: '2026-12-27T09:00:00Z' }
  ],
  highPriorityExceptions: [
    { id: 'e1', exceptionCode: 'EXC-2026-0001', transactionReference: 'PAY-FAIL-0001', category: 'ComplianceReview', severity: 'Critical', status: 'Open', assignedAnalystName: null, createdAtUtc: '2026-12-27T10:00:00Z' }
  ],
  reconciliation: { totalResults: 20, matched: 8, amountMismatch: 3, missingInternalTransaction: 2, missingSettlementRecord: 4, pendingReview: 2, resolved: 1 }
};

function stateWith(overrides: Partial<StoreDashboardState>): Record<string, unknown> {
  return {
    app: { sidebarCollapsed: false },
    auth: { user: { id: '1', email: 'analyst@bankops360.demo', fullName: 'Priya Sharma', roles: ['OperationsAnalyst'] }, loading: false, error: null, initialized: true },
    dashboard: { ...initialDashboardState, summary, ...overrides }
  };
}

describe('DashboardComponent', () => {
  let fixture: ComponentFixture<DashboardComponent>;
  let store: MockStore;

  async function setup(overrides: Partial<StoreDashboardState> = {}): Promise<void> {
    await TestBed.configureTestingModule({
      imports: [SharedModule, NoopAnimationsModule, RouterTestingModule],
      declarations: [DashboardComponent],
      providers: [provideMockStore({ initialState: stateWith(overrides) })]
    }).compileComponents();

    store = TestBed.inject(MockStore);
    spyOn(store, 'dispatch').and.callThrough();
    fixture = TestBed.createComponent(DashboardComponent);
    fixture.detectChanges();
  }

  it('dispatches loadDashboard on init', async () => {
    await setup();
    expect(store.dispatch).toHaveBeenCalledWith(loadDashboard());
  });

  it('renders the headline metrics from the API summary', async () => {
    await setup();
    const text = fixture.nativeElement.textContent as string;
    expect(text).toContain('Total transactions');
    expect(text).toContain('120');
    expect(text).toContain('500,000.00 USD');
    expect(text).toContain('53.3%');
    expect(text).toContain('Open exceptions');
    const cards = fixture.debugElement.nativeElement.querySelectorAll('app-stat-card');
    expect(cards.length).toBe(10);
  });

  it('renders recent failed payments and high-priority exceptions', async () => {
    await setup();
    const text = fixture.nativeElement.textContent as string;
    expect(text).toContain('PAY-FAIL-0001');
    expect(text).toContain('Insufficient funds in source account');
    expect(text).toContain('EXC-2026-0001');
    expect(text).toContain('Compliance review');
    expect(text).toContain('Unassigned');
  });

  it('shows a loading indicator instead of the metrics while the summary is loading', async () => {
    await setup({ summary: null, summaryLoading: true });
    const text = fixture.nativeElement.textContent as string;
    expect(text).toContain('Loading dashboard metrics');
    expect(fixture.debugElement.nativeElement.querySelectorAll('app-stat-card').length).toBe(0);
  });

  it('shows an error notice and retries when the summary request fails', async () => {
    await setup({ summary: null, summaryError: 'The API is unavailable.' });
    expect(fixture.nativeElement.textContent).toContain('The API is unavailable.');

    const button = fixture.debugElement.nativeElement.querySelector('.notice--error button') as HTMLButtonElement;
    button.click();
    expect(store.dispatch).toHaveBeenCalledWith(loadDashboard());
  });

  it('shows empty states when there are no failed payments and no high-priority exceptions', async () => {
    await setup({ summary: { ...summary, recentFailedPayments: [], highPriorityExceptions: [] } });
    const text = fixture.nativeElement.textContent as string;
    expect(text).toContain('No failed payments');
    expect(text).toContain('No high-priority exceptions');
  });

  it('updates stat card inputs through the StatCardComponent', async () => {
    await setup();
    const statCards = fixture.debugElement.queryAll((el) => el.componentInstance instanceof StatCardComponent);
    const labels = statCards.map((el) => (el.componentInstance as StatCardComponent).label);
    expect(labels).toContain('Failed transactions');
    expect(labels).toContain('Reconciliation discrepancies');
  });
});
