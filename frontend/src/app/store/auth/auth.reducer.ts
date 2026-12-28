import { Action, createReducer, on } from '@ngrx/store';
import { createFeatureSelector, createSelector } from '@ngrx/store';
import { Role, UserInfo } from '../../core/models/models';
import * as AuthActions from './auth.actions';

export interface AuthState {
  user: UserInfo | null;
  loading: boolean;
  error: string | null;
  initialized: boolean;
}

export const initialAuthState: AuthState = {
  user: null,
  loading: false,
  error: null,
  initialized: false
};

const baseReducer = createReducer(
  initialAuthState,
  on(AuthActions.login, (state) => ({ ...state, loading: true, error: null })),
  on(AuthActions.loginSuccess, (state, { user }) => ({ ...state, user, loading: false, error: null, initialized: true })),
  on(AuthActions.loginFailure, (state, { error }) => ({ ...state, user: null, loading: false, error })),
  on(AuthActions.sessionLoaded, (state, { user }) => ({ ...state, user, initialized: true, loading: false })),
  on(AuthActions.logout, (state) => ({ ...state, loading: true })),
  on(AuthActions.logoutSuccess, () => ({ ...initialAuthState, initialized: true }))
);

export function authReducer(state: AuthState | undefined, action: Action): AuthState {
  return baseReducer(state, action);
}

export const selectAuthState = createFeatureSelector<AuthState>('auth');
export const selectUser = createSelector(selectAuthState, (state) => state.user);
export const selectIsAuthenticated = createSelector(selectAuthState, (state) => !!state.user);
export const selectAuthLoading = createSelector(selectAuthState, (state) => state.loading);
export const selectAuthError = createSelector(selectAuthState, (state) => state.error);
export const selectAuthInitialized = createSelector(selectAuthState, (state) => state.initialized);
export const selectRoles = createSelector(selectAuthState, (state): Role[] => state.user?.roles ?? []);
export const selectHasRole = (roles: Role[]) =>
  createSelector(selectRoles, (userRoles) => roles.some((role) => userRoles.includes(role)));

/** Administrator or Operations Analyst: roles that may change operational records in the UI. */
export const selectCanOperate = createSelector(selectRoles, (roles) =>
  roles.includes('Administrator') || roles.includes('OperationsAnalyst')
);
export const selectIsAdmin = createSelector(selectRoles, (roles) => roles.includes('Administrator'));
export const selectIsAuditorOnly = createSelector(
  selectRoles,
  (roles) => roles.includes('Auditor') && !roles.includes('Administrator') && !roles.includes('OperationsAnalyst')
);
