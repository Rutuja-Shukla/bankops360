import { authReducer, initialAuthState, selectCanOperate, selectIsAdmin, selectIsAuthenticated } from './auth.reducer';
import * as AuthActions from './auth.actions';
import { AppState } from '../app/app.state';
import { UserInfo } from '../../core/models/models';

const analyst: UserInfo = { id: 'u1', email: 'analyst@bankops360.demo', fullName: 'Priya Sharma', roles: ['OperationsAnalyst'] };
const auditor: UserInfo = { id: 'u2', email: 'auditor@bankops360.demo', fullName: 'Sofia Alvarez', roles: ['Auditor'] };
const admin: UserInfo = { id: 'u3', email: 'admin@bankops360.demo', fullName: 'Aarav Mehta', roles: ['Administrator'] };

describe('authReducer', () => {
  it('starts unauthenticated', () => {
    expect(initialAuthState.user).toBeNull();
    expect(initialAuthState.initialized).toBeFalse();
  });

  it('sets loading on login and stores the user on success', () => {
    const loading = authReducer(initialAuthState, AuthActions.login({ email: 'a@b.c', password: 'x' }));
    expect(loading.loading).toBeTrue();
    expect(loading.error).toBeNull();

    const success = authReducer(loading, AuthActions.loginSuccess({ user: analyst }));
    expect(success.user).toEqual(analyst);
    expect(success.loading).toBeFalse();
    expect(success.initialized).toBeTrue();
  });

  it('stores the error on login failure', () => {
    const state = authReducer(initialAuthState, AuthActions.loginFailure({ error: 'Invalid email or password.' }));
    expect(state.user).toBeNull();
    expect(state.error).toBe('Invalid email or password.');
    expect(state.loading).toBeFalse();
  });

  it('restores the session on sessionLoaded (including the anonymous case)', () => {
    const authed = authReducer(initialAuthState, AuthActions.sessionLoaded({ user: auditor }));
    expect(authed.user).toEqual(auditor);
    expect(authed.initialized).toBeTrue();

    const anonymous = authReducer(authed, AuthActions.sessionLoaded({ user: null }));
    expect(anonymous.user).toBeNull();
    expect(anonymous.initialized).toBeTrue();
  });

  it('clears the user on logout success', () => {
    const authed = authReducer(initialAuthState, AuthActions.loginSuccess({ user: admin }));
    const state = authReducer(authed, AuthActions.logoutSuccess());
    expect(state.user).toBeNull();
    expect(state.initialized).toBeTrue();
  });
});

describe('auth selectors', () => {
  const stateWith = (user: UserInfo | null): AppState =>
    ({ auth: { user, loading: false, error: null, initialized: true } } as AppState);

  it('selectIsAuthenticated reflects the user', () => {
    expect(selectIsAuthenticated(stateWith(analyst))).toBeTrue();
    expect(selectIsAuthenticated(stateWith(null))).toBeFalse();
  });

  it('selectCanOperate is true for administrators and analysts only', () => {
    expect(selectCanOperate(stateWith(admin))).toBeTrue();
    expect(selectCanOperate(stateWith(analyst))).toBeTrue();
    expect(selectCanOperate(stateWith(auditor))).toBeFalse();
    expect(selectCanOperate(stateWith(null))).toBeFalse();
  });

  it('selectIsAdmin is true only for administrators', () => {
    expect(selectIsAdmin(stateWith(admin))).toBeTrue();
    expect(selectIsAdmin(stateWith(analyst))).toBeFalse();
  });
});
