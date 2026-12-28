import { dashboardReducer, initialDashboardState, selectActivities, selectSummary } from '../dashboard/dashboard.reducer';
import * as DashboardActions from '../dashboard/dashboard.actions';
import { defaultTransactionQuery, initialTransactionsState, transactionsReducer } from './transactions.reducer';
import * as TransactionsActions from './transactions.actions';
import { initialExceptionsState, exceptionsReducer, selectExceptionQuery } from '../exceptions/exceptions.reducer';
import * as ExceptionsActions from '../exceptions/exceptions.actions';
import { AppState } from '../app/app.state';
import { DashboardSummary, ExceptionDetail, ExceptionItem, Transaction } from '../../core/models/models';

const summary = {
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
  recentFailedPayments: [],
  highPriorityExceptions: [],
  reconciliation: { totalResults: 20, matched: 8, amountMismatch: 3, missingInternalTransaction: 2, missingSettlementRecord: 4, pendingReview: 2, resolved: 1 }
} as DashboardSummary;

describe('dashboardReducer', () => {
  it('tracks the loading state for each dashboard section', () => {
    const state = dashboardReducer(initialDashboardState, DashboardActions.loadSummary());
    expect(state.summaryLoading).toBeTrue();
    expect(state.summary).toBeNull();
  });

  it('stores summary on success and clears loading', () => {
    const state = dashboardReducer(dashboardReducer(initialDashboardState, DashboardActions.loadSummary()), DashboardActions.loadSummarySuccess({ summary }));
    expect(state.summaryLoading).toBeFalse();
    expect(state.summary?.totalTransactions).toBe(120);
  });

  it('stores errors on failure', () => {
    const state = dashboardReducer(initialDashboardState, DashboardActions.loadSummaryFailure({ error: 'API down' }));
    expect(state.summaryLoading).toBeFalse();
    expect(state.summaryError).toBe('API down');
  });

  it('stores recent activities', () => {
    const state = dashboardReducer(
      initialDashboardState,
      DashboardActions.loadRecentActivitiesSuccess({ activities: [{ id: 'a1', entityType: 'Transaction', entityId: 't1', action: 'LoginSucceeded', previousValue: null, newValue: null, performedBy: 'Priya', timestampUtc: '2026-12-28T10:00:00Z', description: 'Signed in' }] })
    );
    expect(state.activities.length).toBe(1);
  });

  it('selectors return the summary and activities', () => {
    const appState = { dashboard: { ...initialDashboardState, summary, activities: [] } } as unknown as AppState;
    expect(selectSummary(appState)?.paymentSuccessRate).toBe(53.3);
    expect(selectActivities(appState)).toEqual([]);
  });
});

describe('transactionsReducer', () => {
  const tx = { id: 't1', referenceNumber: 'PAY-1', status: 'Failed' } as Transaction;

  it('loads the list and total count', () => {
    const loading = transactionsReducer(initialTransactionsState, TransactionsActions.loadTransactions());
    expect(loading.loading).toBeTrue();

    const state = transactionsReducer(loading, TransactionsActions.loadTransactionsSuccess({ result: { items: [tx], page: 1, pageSize: 10, totalCount: 1, totalPages: 1 } }));
    expect(state.loading).toBeFalse();
    expect(state.items).toEqual([tx]);
    expect(state.totalCount).toBe(1);
  });

  it('records list failures', () => {
    const state = transactionsReducer(initialTransactionsState, TransactionsActions.loadTransactionsFailure({ error: 'boom' }));
    expect(state.error).toBe('boom');
    expect(state.loading).toBeFalse();
  });

  it('merges query changes without dropping existing filters', () => {
    const state = transactionsReducer(initialTransactionsState, TransactionsActions.setTransactionQuery({ changes: { status: 'Failed', page: 2 } }));
    expect(state.query.status).toBe('Failed');
    expect(state.query.page).toBe(2);
    expect(state.query.pageSize).toBe(defaultTransactionQuery.pageSize);
    expect(state.query.sortBy).toBe('transactionDate');
  });

  it('handles detail loading, success and failure', () => {
    const loading = transactionsReducer(initialTransactionsState, TransactionsActions.loadTransaction({ id: 't1' }));
    expect(loading.detailLoading).toBeTrue();

    const detail = { transaction: tx, history: [], exceptions: [], retryAttempts: [], isRetryEligible: true, retriesRemaining: 3 };
    const success = transactionsReducer(loading, TransactionsActions.loadTransactionSuccess({ detail }));
    expect(success.detailLoading).toBeFalse();
    expect(success.detail?.isRetryEligible).toBeTrue();

    const failure = transactionsReducer(loading, TransactionsActions.loadTransactionFailure({ error: 'not found' }));
    expect(failure.detailLoading).toBeFalse();
    expect(failure.detailError).toBe('not found');
  });

  it('tracks retrying state during a retry request', () => {
    const retrying = transactionsReducer(initialTransactionsState, TransactionsActions.retryTransaction({ id: 't1', idempotencyKey: 'key' }));
    expect(retrying.retrying).toBeTrue();

    const failed = transactionsReducer(retrying, TransactionsActions.retryTransactionFailure({ error: 'limit reached' }));
    expect(failed.retrying).toBeFalse();
    expect(failed.retryError).toBe('limit reached');
  });
});

describe('exceptionsReducer', () => {
  it('merges query changes', () => {
    const state = exceptionsReducer(initialExceptionsState, ExceptionsActions.setExceptionQuery({ changes: { severity: 'Critical', openOnly: true } }));
    expect(state.query.severity).toBe('Critical');
    expect(state.query.openOnly).toBeTrue();
    expect(selectExceptionQuery({ exceptions: state } as AppState).page).toBe(1);
  });

  it('tracks saving for mutations and clears it on success or failure', () => {
    const saving = exceptionsReducer(initialExceptionsState, ExceptionsActions.updateExceptionStatus({ id: 'e1', status: 'Investigating' }));
    expect(saving.saving).toBeTrue();

    const success = exceptionsReducer(saving, ExceptionsActions.exceptionMutationSuccess({ id: 'e1', message: 'Exception status updated.' }));
    expect(success.saving).toBeFalse();
    expect(success.actionError).toBeNull();

    const failure = exceptionsReducer(saving, ExceptionsActions.exceptionMutationFailure({ error: 'Invalid transition' }));
    expect(failure.saving).toBeFalse();
    expect(failure.actionError).toBe('Invalid transition');
  });

  it('stores the exception detail', () => {
    const detail = { exception: { id: 'e1' } as ExceptionItem, notes: [], history: [], allowedNextStatuses: ['Investigating'] } as unknown as ExceptionDetail;
    const state = exceptionsReducer(initialExceptionsState, ExceptionsActions.loadExceptionSuccess({ detail }));
    expect(state.detail).toEqual(detail);
    expect(state.detailLoading).toBeFalse();
  });
});
