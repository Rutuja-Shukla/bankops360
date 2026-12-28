import { Injectable } from '@angular/core';
import { HttpErrorResponse, HttpEvent, HttpHandler, HttpInterceptor, HttpRequest } from '@angular/common/http';
import { Store } from '@ngrx/store';
import { Observable, throwError } from 'rxjs';
import { catchError } from 'rxjs/operators';
import { AppState } from '../../store/app/app.state';
import { logoutSuccess } from '../../store/auth/auth.actions';
import { NotificationService } from '../services/notification.service';
import { extractErrorMessage } from '../utils/format';

/**
 * Central HTTP error handling.
 *  - 401 on a non-auth endpoint clears the session state (the logout effect redirects to /login).
 *  - Other errors are shown as a notification.
 * The original error is re-thrown so effects and components can react to failures.
 */
@Injectable()
export class ErrorInterceptor implements HttpInterceptor {
  constructor(private readonly store: Store<AppState>, private readonly notifications: NotificationService) {}

  intercept(req: HttpRequest<unknown>, next: HttpHandler): Observable<HttpEvent<unknown>> {
    return next.handle(req).pipe(
      catchError((error: HttpErrorResponse) => {
        const isLogin = req.url.includes('/auth/login');
        const isSessionProbe = req.url.includes('/auth/me');

        if (error.status === 401 && !isLogin && !isSessionProbe) {
          this.store.dispatch(logoutSuccess());
        } else if (!isSessionProbe && !isLogin) {
          // Login failures are shown inline on the login page.
          this.notifications.error(extractErrorMessage(error));
        }

        return throwError(() => error);
      })
    );
  }
}
