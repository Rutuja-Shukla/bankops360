import { NgModule } from '@angular/core';
import { RouterModule, Routes } from '@angular/router';
import { LayoutComponent } from './core/layout/layout.component';
import { AuthGuard, RoleGuard } from './core/guards/auth.guard';

const routes: Routes = [
  {
    path: 'login',
    loadChildren: () => import('./features/auth/auth.module').then((m) => m.AuthModule)
  },
  {
    path: '',
    component: LayoutComponent,
    canActivate: [AuthGuard],
    children: [
      { path: '', redirectTo: 'dashboard', pathMatch: 'full' },
      {
        path: 'dashboard',
        data: { title: 'Dashboard' },
        loadChildren: () => import('./features/dashboard/dashboard.module').then((m) => m.DashboardModule)
      },
      {
        path: 'transactions',
        data: { title: 'Transactions' },
        loadChildren: () => import('./features/transactions/transactions.module').then((m) => m.TransactionsModule)
      },
      {
        path: 'exceptions',
        data: { title: 'Exceptions' },
        loadChildren: () => import('./features/exceptions/exceptions.module').then((m) => m.ExceptionsModule)
      },
      {
        path: 'payment-retries',
        data: { title: 'Payment retries', roles: ['Administrator', 'OperationsAnalyst'] },
        canActivate: [RoleGuard],
        loadChildren: () => import('./features/payment-retries/payment-retries.module').then((m) => m.PaymentRetriesModule)
      },
      {
        path: 'reconciliation',
        data: { title: 'Reconciliation' },
        loadChildren: () => import('./features/reconciliation/reconciliation.module').then((m) => m.ReconciliationModule)
      },
      {
        path: 'audit',
        data: { title: 'Audit trail', roles: ['Administrator', 'Auditor'] },
        canActivate: [RoleGuard],
        loadChildren: () => import('./features/audit-trail/audit-trail.module').then((m) => m.AuditTrailModule)
      },
      {
        path: 'users',
        data: { title: 'User management', roles: ['Administrator'] },
        canActivate: [RoleGuard],
        loadChildren: () => import('./features/user-management/user-management.module').then((m) => m.UserManagementModule)
      }
    ]
  },
  { path: '**', redirectTo: 'dashboard' }
];

@NgModule({
  imports: [RouterModule.forRoot(routes, { scrollPositionRestoration: 'top' })],
  exports: [RouterModule]
})
export class AppRoutingModule {}
