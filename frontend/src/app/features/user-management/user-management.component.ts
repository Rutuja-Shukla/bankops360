import { Component, OnDestroy, OnInit } from '@angular/core';
import { FormBuilder, FormGroup, Validators } from '@angular/forms';
import { MatDialog } from '@angular/material/dialog';
import { Subject } from 'rxjs';
import { takeUntil } from 'rxjs/operators';
import { UserService } from '../../core/services/api-services';
import { NotificationService } from '../../core/services/notification.service';
import { ConfirmDialogComponent, ConfirmDialogData } from '../../shared/components/confirm-dialog.component';
import { ROLES, Role, User } from '../../core/models/models';
import { enumLabel } from '../../core/utils/format';
import { noWhitespaceValidator, strongPasswordValidator, trimmedMinLength } from '../../shared/validators/form-validators';

/** Administrator-only user and role management for the demonstration accounts. */
@Component({
  selector: 'app-user-management',
  templateUrl: './user-management.component.html',
  styleUrls: ['./user-management.component.scss']
})
export class UserManagementComponent implements OnInit, OnDestroy {
  readonly roles = ROLES;
  readonly enumLabel = enumLabel;

  users: User[] = [];
  loading = false;
  saving = false;
  createForm: FormGroup;

  private readonly destroy$ = new Subject<void>();

  constructor(
    private readonly userService: UserService,
    private readonly fb: FormBuilder,
    private readonly dialog: MatDialog,
    private readonly notifications: NotificationService
  ) {
    this.createForm = this.fb.nonNullable.group({
      email: ['', [Validators.required, Validators.email]],
      fullName: ['', [Validators.required, noWhitespaceValidator, trimmedMinLength(2)]],
      password: ['', [Validators.required, strongPasswordValidator]],
      role: ['OperationsAnalyst' as Role, Validators.required]
    });
  }

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.loading = true;
    this.userService
      .getUsers()
      .pipe(takeUntil(this.destroy$))
      .subscribe({
        next: (users) => {
          this.users = users;
          this.loading = false;
        },
        error: () => {
          this.loading = false;
        }
      });
  }

  createUser(): void {
    if (this.createForm.invalid) {
      this.createForm.markAllAsTouched();
      return;
    }
    const value = this.createForm.getRawValue() as { email: string; fullName: string; password: string; role: Role };
    this.saving = true;
    this.userService
      .createUser({ email: value.email.trim().toLowerCase(), fullName: value.fullName.trim(), password: value.password, role: value.role })
      .pipe(takeUntil(this.destroy$))
      .subscribe({
        next: (created) => {
          this.saving = false;
          this.notifications.success(`User ${created.email} created with role ${enumLabel(created.role)}.`);
          this.createForm.reset({ email: '', fullName: '', password: '', role: 'OperationsAnalyst' });
          this.load();
        },
        error: () => {
          this.saving = false;
        }
      });
  }

  onRoleSelected(user: User, event: Event): void {
    const select = event.target as HTMLSelectElement;
    const role = select.value as Role;
    if (role === user.role) {
      return;
    }

    const data: ConfirmDialogData = {
      title: 'Change user role',
      message: `Change the role of ${user.fullName} (${user.email}) from ${enumLabel(user.role)} to ${enumLabel(role)}?`,
      confirmLabel: 'Change role'
    };

    this.dialog
      .open(ConfirmDialogComponent, { data, width: '460px', autoFocus: false })
      .afterClosed()
      .pipe(takeUntil(this.destroy$))
      .subscribe((confirmed) => {
        if (!confirmed) {
          select.value = user.role; // revert the select
          return;
        }
        this.userService.changeRole(user.id, role).subscribe({
          next: (updated) => {
            this.notifications.success(`${updated.email} is now ${enumLabel(updated.role)}.`);
            this.load();
          },
          error: () => {
            select.value = user.role;
            this.load();
          }
        });
      });
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }
}
