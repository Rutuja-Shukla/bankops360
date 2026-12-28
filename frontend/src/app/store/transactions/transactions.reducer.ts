import { Action, createFeatureSelector, createReducer, createSelector, on } from '@ngrx/store';
import { Transaction, TransactionDetail, TransactionQuery } from '../../core/models/models';
import * as TransactionsActions from './transactions.actions';

export interface TransactionsState {
  items: Transaction[];
  totalCount: number;
  loading: boolean;
  error: string | null;
  query: TransactionQuery;
  detail: TransactionDetail | null;
  detailLoading: boolean;
  detailError: string | null;
  retrying: boolean;
  retryError: string | null;
}

export const defaultTransactionQuery: TransactionQuery = {
  page: 1,
  pageSize: 10,
  search: '',
  status: '',
  paymentType: '',
  currency: '',
  dateFrom: '',
  dateTo: '',
  sortBy: 'transactionDate',
  sortOrder: 'desc'
};

export const initialTransactionsState: TransactionsState = {
  items: [],
  totalCount: 0,
  loading: false,
  error: null,
  query: defaultTransactionQuery,
  detail: null,
  detailLoading: false,
  detailError: null,
  retrying: false,
  retryError: null
};

const baseReducer = createReducer(
  initialTransactionsState,
  on(TransactionsActions.loadTransactions, (state) => ({ ...state, loading: true, error: null })),
  on(TransactionsActions.loadTransactionsSuccess, (state, { result }) => ({
    ...state,
    items: result.items,
    totalCount: result.totalCount,
    loading: false
  })),
  on(TransactionsActions.loadTransactionsFailure, (state, { error }) => ({ ...state, loading: false, error })),
  on(TransactionsActions.setTransactionQuery, (state, { changes }) => ({
    ...state,
    query: { ...state.query, ...changes }
  })),
  on(TransactionsActions.loadTransaction, (state) => ({ ...state, detailLoading: true, detailError: null, detail: null })),
  on(TransactionsActions.loadTransactionSuccess, (state, { detail }) => ({ ...state, detail, detailLoading: false })),
  on(TransactionsActions.loadTransactionFailure, (state, { error }) => ({ ...state, detailLoading: false, detailError: error })),
  on(TransactionsActions.clearTransactionDetail, (state) => ({ ...state, detail: null, detailError: null })),
  on(TransactionsActions.retryTransaction, (state) => ({ ...state, retrying: true, retryError: null })),
  on(TransactionsActions.retryTransactionSuccess, (state) => ({ ...state, retrying: false })),
  on(TransactionsActions.retryTransactionFailure, (state, { error }) => ({ ...state, retrying: false, retryError: error }))
);

export function transactionsReducer(state: TransactionsState | undefined, action: Action): TransactionsState {
  return baseReducer(state, action);
}

export const selectTransactionsState = createFeatureSelector<TransactionsState>('transactions');
export const selectTransactions = createSelector(selectTransactionsState, (state) => state.items);
export const selectTransactionsTotal = createSelector(selectTransactionsState, (state) => state.totalCount);
export const selectTransactionsLoading = createSelector(selectTransactionsState, (state) => state.loading);
export const selectTransactionsError = createSelector(selectTransactionsState, (state) => state.error);
export const selectTransactionQuery = createSelector(selectTransactionsState, (state) => state.query);
export const selectTransactionDetail = createSelector(selectTransactionsState, (state) => state.detail);
export const selectTransactionDetailLoading = createSelector(selectTransactionsState, (state) => state.detailLoading);
export const selectTransactionDetailError = createSelector(selectTransactionsState, (state) => state.detailError);
export const selectRetrying = createSelector(selectTransactionsState, (state) => state.retrying);
