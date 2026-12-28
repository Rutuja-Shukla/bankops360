import { Component, OnDestroy } from '@angular/core';
import { NavigationEnd, Router } from '@angular/router';
import { Store } from '@ngrx/store';
import { Observable, Subject } from 'rxjs';
import { filter, map, takeUntil } from 'rxjs/operators';
import { Role } from '../models/models';
import { AppState, selectSidebarCollapsed, toggleSidebar } from '../../store/app/app.state';
import { logout } from '../../store/auth/auth.actions';
import { selectCanOperate, selectIsAdmin, selectIsAuditorOnly, selectRoles, selectUser } from '../../store/auth/auth.selectors';
import { enumLabel } from '../utils/format';

interface NavItem {
  label: string;
  icon: string;
  path: string;
  roles?: Role[];
}

/** Application shell: fixed sidebar, top navigation bar, breadcrumbs and the routed page content. */
@Component({
  selector: 'app-layout',
  templateUrl: './layout.component.html',
  styleUrls: ['./layout.component.scss']
})
export class LayoutComponent implements OnDestroy {
  readonly user$ = this.store.select(selectUser);
  readonly collapsed$ = this.store.select(selectSidebarCollapsed);
  readonly canOperate$ = this.store.select(selectCanOperate);
  readonly isAdmin$ = this.store.select(selectIsAdmin);
  readonly roles$ = this.store.select(selectRoles);
  readonly isAuditorOnly$ = this.store.select(selectIsAuditorOnly);
  readonly navItems$: Observable<NavItem[]>;
  readonly pageTitle$: Observable<string>;
  readonly today = new Date();

  mobileOpen = false;
  private readonly destroy$ = new Subject<void>();

  constructor(private readonly store: Store<AppState>, private readonly router: Router) {
    const allItems: NavItem[] = [
      { label: 'Dashboard', icon: 'space_dashboard', path: '/dashboard' },
      { label: 'Transactions', icon: 'swap_horiz', path: '/transactions' },
      { label: 'Exceptions', icon: 'report_problem', path: '/exceptions' },
      { label: 'Payment retries', icon: 'replay', path: '/payment-retries', roles: ['Administrator', 'OperationsAnalyst'] },
      { label: 'Reconciliation', icon: 'account_balance', path: '/reconciliation' },
      { label: 'Audit trail', icon: 'history', path: '/audit', roles: ['Administrator', 'Auditor'] },
      { label: 'User management', icon: 'manage_accounts', path: '/users', roles: ['Administrator'] }
    ];

    this.navItems$ = this.roles$.pipe(
      map((roles) => allItems.filter((item) => !item.roles || item.roles.some((role) => roles.includes(role))))
    );

    this.pageTitle$ = this.router.events.pipe(
      filter((event): event is NavigationEnd => event instanceof NavigationEnd),
      map(() => this.resolveTitle()),
      takeUntil(this.destroy$)
    );

    this.router.events.pipe(filter((event) => event instanceof NavigationEnd), takeUntil(this.destroy$)).subscribe(() => {
      this.mobileOpen = false;
    });
  }

  private resolveTitle(): string {
    let route = this.router.routerState.snapshot.root;
    while (route.firstChild) {
      route = route.firstChild;
    }
    return (route.data['title'] as string | undefined) ?? 'BankOps 360';
  }

  roleLabel(roles: readonly Role[]): string {
    if (roles.includes('Administrator')) {
      return 'Administrator';
    }
    if (roles.includes('OperationsAnalyst')) {
      return 'Operations Analyst';
    }
    if (roles.includes('Auditor')) {
      return 'Auditor';
    }
    return roles.map((role) => enumLabel(role)).join(', ');
  }

  toggleSidebar(): void {
    this.store.dispatch(toggleSidebar());
  }

  toggleMobile(): void {
    this.mobileOpen = !this.mobileOpen;
  }

  logout(): void {
    this.store.dispatch(logout());
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }
}
