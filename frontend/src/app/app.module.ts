import { APP_INITIALIZER, NgModule } from '@angular/core';
import { BrowserModule } from '@angular/platform-browser';
import { BrowserAnimationsModule } from '@angular/platform-browser/animations';
import { HTTP_INTERCEPTORS, HttpClientModule, HttpClientXsrfModule } from '@angular/common/http';
import { Store, StoreModule } from '@ngrx/store';
import { EffectsModule } from '@ngrx/effects';
import { StoreDevtoolsModule } from '@ngrx/store-devtools';
import { firstValueFrom, of } from 'rxjs';
import { catchError, switchMap } from 'rxjs/operators';

import { AppRoutingModule } from './app-routing.module';
import { AppComponent } from './app.component';
import { LayoutComponent } from './core/layout/layout.component';
import { AuthService } from './core/services/api-services';
import { CredentialsInterceptor } from './core/interceptors/credentials.interceptor';
import { ErrorInterceptor } from './core/interceptors/error.interceptor';
import { SharedModule } from './shared/shared.module';
import { environment } from '../environments/environment';
import { AppState, appReducer } from './store/app/app.state';
import { authReducer } from './store/auth/auth.reducer';
import { AuthEffects } from './store/auth/auth.effects';
import { sessionLoaded } from './store/auth/auth.actions';

/**
 * Startup task: obtain a CSRF token (so write requests can send X-XSRF-TOKEN) and restore the
 * authentication session from the HttpOnly cookie via GET /auth/me.
 */
export function initializeSession(store: Store<AppState>, authService: AuthService): () => Promise<void> {
  return () => {
    const request$ = authService.csrf().pipe(
      catchError(() => of(null)),
      switchMap(() => authService.me().pipe(catchError(() => of(null))))
    );

    return firstValueFrom(request$).then((user) => {
      store.dispatch(sessionLoaded({ user }));
    });
  };
}

@NgModule({
  declarations: [AppComponent, LayoutComponent],
  imports: [
    BrowserModule,
    BrowserAnimationsModule,
    HttpClientModule,
    HttpClientXsrfModule.withOptions({ cookieName: 'XSRF-TOKEN', headerName: 'X-XSRF-TOKEN' }),
    StoreModule.forRoot({ app: appReducer, auth: authReducer }),
    EffectsModule.forRoot([AuthEffects]),
    StoreDevtoolsModule.instrument({ maxAge: 25, logOnly: environment.production, name: 'BankOps 360' }),
    AppRoutingModule,
    SharedModule
  ],
  providers: [
    { provide: HTTP_INTERCEPTORS, useClass: CredentialsInterceptor, multi: true },
    { provide: HTTP_INTERCEPTORS, useClass: ErrorInterceptor, multi: true },
    { provide: APP_INITIALIZER, useFactory: initializeSession, deps: [Store, AuthService], multi: true }
  ],
  bootstrap: [AppComponent]
})
export class AppModule {}
