import { Injectable } from '@angular/core';
import { ActivatedRouteSnapshot, CanActivate, Router, UrlTree } from '@angular/router';
import { Store } from '@ngrx/store';
import { Observable } from 'rxjs';
import { map, take } from 'rxjs/operators';
import { AppState } from '../../store/app/app.state';
import { selectIsAuthenticated, selectUser } from '../../store/auth/auth.selectors';

/** Blocks routes for anonymous users and sends them to the login page. */
@Injectable({ providedIn: 'root' })
export class AuthGuard implements CanActivate {
  constructor(private readonly store: Store<AppState>, private readonly router: Router) {}

  canActivate(): Observable<boolean | UrlTree> {
    return this.store.select(selectIsAuthenticated).pipe(
      take(1),
      map((isAuthenticated) => (isAuthenticated ? true : this.router.parseUrl('/login')))
    );
  }
}

/** Role-based route guard. Configure allowed roles in route data: { roles: ['Administrator'] }. */
@Injectable({ providedIn: 'root' })
export class RoleGuard implements CanActivate {
  constructor(private readonly store: Store<AppState>, private readonly router: Router) {}

  canActivate(route: ActivatedRouteSnapshot): Observable<boolean | UrlTree> {
    const allowedRoles = (route.data['roles'] as string[] | undefined) ?? [];
    return this.store.select(selectUser).pipe(
      take(1),
      map((user) => {
        if (!user) {
          return this.router.parseUrl('/login');
        }
        if (allowedRoles.length === 0 || user.roles.some((role) => allowedRoles.includes(role))) {
          return true;
        }
        return this.router.parseUrl('/dashboard');
      })
    );
  }
}
