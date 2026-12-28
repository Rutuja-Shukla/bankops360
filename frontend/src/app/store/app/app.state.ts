import { Action, createAction, createReducer, on, props } from '@ngrx/store';
import { createFeatureSelector, createSelector } from '@ngrx/store';
import { AuthState } from '../auth/auth.reducer';
import { DashboardState } from '../dashboard/dashboard.reducer';
import { TransactionsState } from '../transactions/transactions.reducer';
import { ExceptionsState } from '../exceptions/exceptions.reducer';

/** UI state that is not owned by a single feature. */
export interface AppUiState {
  sidebarCollapsed: boolean;
}

export const initialUiState: AppUiState = { sidebarCollapsed: false };

export const toggleSidebar = createAction('[App] Toggle sidebar');
export const setSidebarCollapsed = createAction('[App] Set sidebar collapsed', props<{ collapsed: boolean }>());

const uiReducer = createReducer(
  initialUiState,
  on(toggleSidebar, (state) => ({ ...state, sidebarCollapsed: !state.sidebarCollapsed })),
  on(setSidebarCollapsed, (state, { collapsed }) => ({ ...state, sidebarCollapsed: collapsed }))
);

export function appReducer(state: AppUiState | undefined, action: Action): AppUiState {
  return uiReducer(state, action);
}

/** Root application state shape (each feature is lazily registered with forFeature). */
export interface AppState {
  app: AppUiState;
  auth: AuthState;
  dashboard: DashboardState;
  transactions: TransactionsState;
  exceptions: ExceptionsState;
}

export const selectUiState = createFeatureSelector<AppUiState>('app');
export const selectSidebarCollapsed = createSelector(selectUiState, (state) => state.sidebarCollapsed);
