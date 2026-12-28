import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, Router, RouterStateSnapshot, UrlTree } from '@angular/router';
import { RouterTestingModule } from '@angular/router/testing';
import { provideMockStore } from '@ngrx/store/testing';
import { firstValueFrom } from 'rxjs';
import { AuthGuard, RoleGuard } from './auth.guard';
import { AppState } from '../../store/app/app.state';
import { UserInfo, Role } from '../models/models';

function stateWith(user: UserInfo | null): AppState {
  return {
    app: { sidebarCollapsed: false },
    auth: { user, loading: false, error: null, initialized: true }
  } as AppState;
}

const admin: UserInfo = { id: '1', email: 'admin@bankops360.demo', fullName: 'Aarav Mehta', roles: ['Administrator'] };
const auditor: UserInfo = { id: '2', email: 'auditor@bankops360.demo', fullName: 'Sofia Alvarez', roles: ['Auditor'] };

function snapshotWithRoles(roles: Role[]): ActivatedRouteSnapshot {
  return { data: { roles } } as unknown as ActivatedRouteSnapshot;
}

describe('AuthGuard', () => {
  it('allows authenticated users', async () => {
    TestBed.configureTestingModule({ providers: [provideMockStore({ initialState: stateWith(auditor) })] });
    const guard = TestBed.inject(AuthGuard);
    const result = await firstValueFrom(guard.canActivate());
    expect(result).toBeTrue();
  });

  it('redirects anonymous users to /login', async () => {
    TestBed.configureTestingModule({ providers: [provideMockStore({ initialState: stateWith(null) })] });
    const guard = TestBed.inject(AuthGuard);
    const result = await firstValueFrom(guard.canActivate());
    expect(result instanceof UrlTree).toBeTrue();
    expect(TestBed.inject(Router).serializeUrl(result as UrlTree)).toBe('/login');
  });
});

describe('RoleGuard', () => {
  it('allows a user who has one of the required roles', async () => {
    TestBed.configureTestingModule({ providers: [provideMockStore({ initialState: stateWith(admin) })] });
    const guard = TestBed.inject(RoleGuard);
    const result = await firstValueFrom(guard.canActivate(snapshotWithRoles(['Administrator'])));
    expect(result).toBeTrue();
  });

  it('redirects a user without the required role to the dashboard', async () => {
    TestBed.configureTestingModule({ providers: [provideMockStore({ initialState: stateWith(auditor) })] });
    const guard = TestBed.inject(RoleGuard);
    const result = await firstValueFrom(guard.canActivate(snapshotWithRoles(['Administrator', 'OperationsAnalyst'])));
    expect(result instanceof UrlTree).toBeTrue();
    expect(TestBed.inject(Router).serializeUrl(result as UrlTree)).toBe('/dashboard');
  });

  it('sends an anonymous user to the login page', async () => {
    TestBed.configureTestingModule({ providers: [provideMockStore({ initialState: stateWith(null) })] });
    const guard = TestBed.inject(RoleGuard);
    const result = await firstValueFrom(guard.canActivate(snapshotWithRoles(['Auditor'])));
    expect(TestBed.inject(Router).serializeUrl(result as UrlTree)).toBe('/login');
  });

  it('allows any authenticated user when no roles are configured', async () => {
    TestBed.configureTestingModule({ providers: [provideMockStore({ initialState: stateWith(auditor) })] });
    const guard = TestBed.inject(RoleGuard);
    const result = await firstValueFrom(guard.canActivate(snapshotWithRoles([])));
    expect(result).toBeTrue();
  });
});
