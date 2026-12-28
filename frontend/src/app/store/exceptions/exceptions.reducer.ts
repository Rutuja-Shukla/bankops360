import { Action, createFeatureSelector, createReducer, createSelector, on } from '@ngrx/store';
import { ExceptionDetail, ExceptionItem, ExceptionQuery } from '../../core/models/models';
import * as ExceptionsActions from './exceptions.actions';

export interface ExceptionsState {
  items: ExceptionItem[];
  totalCount: number;
  loading: boolean;
  error: string | null;
  query: ExceptionQuery;
  detail: ExceptionDetail | null;
  detailLoading: boolean;
  detailError: string | null;
  saving: boolean;
  actionError: string | null;
}

export const defaultExceptionQuery: ExceptionQuery = {
  page: 1,
  pageSize: 10,
  search: '',
  status: '',
  category: '',
  severity: '',
  sortBy: 'createdAt',
  sortOrder: 'desc'
};

export const initialExceptionsState: ExceptionsState = {
  items: [],
  totalCount: 0,
  loading: false,
  error: null,
  query: defaultExceptionQuery,
  detail: null,
  detailLoading: false,
  detailError: null,
  saving: false,
  actionError: null
};

const mutationStart = (state: ExceptionsState): ExceptionsState => ({ ...state, saving: true, actionError: null });

const baseReducer = createReducer(
  initialExceptionsState,
  on(ExceptionsActions.loadExceptions, (state) => ({ ...state, loading: true, error: null })),
  on(ExceptionsActions.loadExceptionsSuccess, (state, { result }) => ({
    ...state,
    items: result.items,
    totalCount: result.totalCount,
    loading: false
  })),
  on(ExceptionsActions.loadExceptionsFailure, (state, { error }) => ({ ...state, loading: false, error })),
  on(ExceptionsActions.setExceptionQuery, (state, { changes }) => ({ ...state, query: { ...state.query, ...changes } })),
  on(ExceptionsActions.loadException, (state) => ({ ...state, detailLoading: true, detailError: null, detail: null })),
  on(ExceptionsActions.loadExceptionSuccess, (state, { detail }) => ({ ...state, detail, detailLoading: false })),
  on(ExceptionsActions.loadExceptionFailure, (state, { error }) => ({ ...state, detailLoading: false, detailError: error })),
  on(ExceptionsActions.clearExceptionDetail, (state) => ({ ...state, detail: null, detailError: null })),
  on(
    ExceptionsActions.createException,
    ExceptionsActions.assignException,
    ExceptionsActions.updateExceptionStatus,
    ExceptionsActions.updateExceptionSeverity,
    ExceptionsActions.addExceptionNote,
    ExceptionsActions.resolveException,
    mutationStart
  ),
  on(ExceptionsActions.exceptionMutationSuccess, (state) => ({ ...state, saving: false, actionError: null })),
  on(ExceptionsActions.exceptionMutationFailure, (state, { error }) => ({ ...state, saving: false, actionError: error }))
);

export function exceptionsReducer(state: ExceptionsState | undefined, action: Action): ExceptionsState {
  return baseReducer(state, action);
}

export const selectExceptionsState = createFeatureSelector<ExceptionsState>('exceptions');
export const selectExceptions = createSelector(selectExceptionsState, (state) => state.items);
export const selectExceptionsTotal = createSelector(selectExceptionsState, (state) => state.totalCount);
export const selectExceptionsLoading = createSelector(selectExceptionsState, (state) => state.loading);
export const selectExceptionsError = createSelector(selectExceptionsState, (state) => state.error);
export const selectExceptionQuery = createSelector(selectExceptionsState, (state) => state.query);
export const selectExceptionDetail = createSelector(selectExceptionsState, (state) => state.detail);
export const selectExceptionDetailLoading = createSelector(selectExceptionsState, (state) => state.detailLoading);
export const selectExceptionDetailError = createSelector(selectExceptionsState, (state) => state.detailError);
export const selectExceptionSaving = createSelector(selectExceptionsState, (state) => state.saving);
