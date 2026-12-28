import { Component } from '@angular/core';
import { FormBuilder, FormGroup, Validators } from '@angular/forms';
import { Store } from '@ngrx/store';
import { AppState } from '../../../store/app/app.state';
import { login } from '../../../store/auth/auth.actions';
import { selectAuthError, selectAuthLoading } from '../../../store/auth/auth.reducer';

interface DemoAccount {
  role: string;
  name: string;
  email: string;
  password: string;
  summary: string;
}

/** Login page. Demonstrates the seeded synthetic accounts and dispatches the NgRx login action. */
@Component({
  selector: 'app-login',
  templateUrl: './login.component.html',
  styleUrls: ['./login.component.scss']
})
export class LoginComponent {
  readonly loading$ = this.store.select(selectAuthLoading);
  readonly error$ = this.store.select(selectAuthError);

  readonly demoAccounts: DemoAccount[] = [
    {
      role: 'Administrator',
      name: 'Aarav Mehta',
      email: 'admin@bankops360.demo',
      password: 'Admin#2026',
      summary: 'Full access: operations, reconciliation, audit trail and user management.'
    },
    {
      role: 'Operations Analyst',
      name: 'Priya Sharma',
      email: 'analyst@bankops360.demo',
      password: 'Analyst#2026',
      summary: 'Investigates exceptions, retries eligible failed payments and reviews discrepancies.'
    },
    {
      role: 'Auditor',
      name: 'Sofia Alvarez',
      email: 'auditor@bankops360.demo',
      password: 'Auditor#2026',
      summary: 'Read-only access to transactions, exception history, reconciliation and audit logs.'
    }
  ];

  readonly form: FormGroup;

  constructor(private readonly fb: FormBuilder, private readonly store: Store<AppState>) {
    this.form = this.fb.group({
      email: ['', [Validators.required, Validators.email]],
      password: ['', [Validators.required]]
    });
  }

  useDemoAccount(account: DemoAccount): void {
    this.form.setValue({ email: account.email, password: account.password });
    this.form.markAsDirty();
  }

  submit(): void {
    if (this.form.invalid || this.form.get('email')?.value === '') {
      this.form.markAllAsTouched();
      return;
    }
    const { email, password } = this.form.getRawValue() as { email: string; password: string };
    this.store.dispatch(login({ email: email.trim(), password }));
  }
}
