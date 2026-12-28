import { createAction, props } from '@ngrx/store';
import { PagedResult, RetryResult, Transaction, TransactionDetail, TransactionQuery } from '../../core/models/models';

export const loadTransactions = createAction('[Transactions] Load list');
export const loadTransactionsSuccess = createAction('[Transactions] Load list success', props<{ result: PagedResult<Transaction> }>());
export const loadTransactionsFailure = createAction('[Transactions] Load list failure', props<{ error: string }>());

export const setTransactionQuery = createAction('[Transactions] Set query', props<{ changes: Partial<TransactionQuery> }>());

export const loadTransaction = createAction('[Transactions] Load detail', props<{ id: string }>());
export const loadTransactionSuccess = createAction('[Transactions] Load detail success', props<{ detail: TransactionDetail }>());
export const loadTransactionFailure = createAction('[Transactions] Load detail failure', props<{ error: string }>());
export const clearTransactionDetail = createAction('[Transactions] Clear detail');

export const retryTransaction = createAction('[Transactions] Retry payment', props<{ id: string; idempotencyKey: string }>());
export const retryTransactionSuccess = createAction('[Transactions] Retry success', props<{ result: RetryResult }>());
export const retryTransactionFailure = createAction('[Transactions] Retry failure', props<{ error: string }>());
