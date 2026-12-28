import { createAction, props } from '@ngrx/store';
import { UserInfo } from '../../core/models/models';

export const login = createAction('[Auth] Login', props<{ email: string; password: string }>());
export const loginSuccess = createAction('[Auth] Login success', props<{ user: UserInfo }>());
export const loginFailure = createAction('[Auth] Login failure', props<{ error: string }>());

/** Dispatched once at startup after GET /auth/me has been checked. */
export const sessionLoaded = createAction('[Auth] Session loaded', props<{ user: UserInfo | null }>());

export const logout = createAction('[Auth] Logout');
export const logoutSuccess = createAction('[Auth] Logout success');
