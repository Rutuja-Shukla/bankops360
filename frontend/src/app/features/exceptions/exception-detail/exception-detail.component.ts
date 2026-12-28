import { Component, OnDestroy, OnInit } from '@angular/core';
import { FormBuilder, FormGroup, Validators } from '@angular/forms';
import { ActivatedRoute } from '@angular/router';
import { MatDialog } from '@angular/material/dialog';
import { Store } from '@ngrx/store';
import { Subject } from 'rxjs';
import { takeUntil } from 'rxjs/operators';
import { AppState } from '../../../store/app/app.state';
import { selectCanOperate } from '../../../store/auth/auth.reducer';
import { ConfirmDialogComponent, ConfirmDialogData } from '../../../shared/components/confirm-dialog.component';
import { UserService } from '../../../core/services/api-services';
import { EXCEPTION_SEVERITIES, ExceptionStatus, ExceptionSeverity, User } from '../../../core/models/models';
import { enumLabel } from '../../../core/utils/format';
import { noWhitespaceValidator, trimmedMinLength } from '../../../shared/validators/form-validators';
import {
  selectExceptionDetail,
  selectExceptionDetailError,
  selectExceptionDetailLoading,
  selectExceptionSaving
} from '../../../store/exceptions/exceptions.reducer';
import {
  addExceptionNote,
  assignException,
  clearExceptionDetail,
  loadException,
  resolveException,
  updateExceptionSeverity,
  updateExceptionStatus
} from '../../../store/exceptions/exceptions.actions';

/** Exception investigation workspace: assignment, priority, status, notes, resolution and history. */
@Component({
  selector: 'app-exception-detail',
  templateUrl: './exception-detail.component.html',
  styleUrls: ['./exception-detail.component.scss']
})
export class ExceptionDetailComponent implements OnInit, OnDestroy {
  readonly detail$ = this.store.select(selectExceptionDetail);
  readonly loading$ = this.store.select(selectExceptionDetailLoading);
  readonly error$ = this.store.select(selectExceptionDetailError);
  readonly saving$ = this.store.select(selectExceptionSaving);
  readonly canOperate$ = this.store.select(selectCanOperate);

  readonly enumLabel = enumLabel;
  readonly severities = EXCEPTION_SEVERITIES;
  readonly resolutionReasons = [
    'Manual reprocessing completed',
    'Customer confirmed correction',
    'Payment retry succeeded',
    'Duplicate confirmed and cancelled',
    'False positive',
    'Compliance review cleared'
  ];

  exceptionId = '';
  analysts: User[] = [];
  private loadedDetailId: string | null = null;
  private readonly destroy$ = new Subject<void>();

  readonly assignForm: FormGroup;
  readonly priorityForm: FormGroup;
  readonly statusForm: FormGroup;
  readonly noteForm: FormGroup;
  readonly resolveForm: FormGroup;

  constructor(
    private readonly store: Store<AppState>,
    private readonly route: ActivatedRoute,
    private readonly fb: FormBuilder,
    private readonly dialog: MatDialog,
    private readonly userService: UserService
  ) {
    this.assignForm = this.fb.nonNullable.group({ analystId: ['', Validators.required] });
    this.priorityForm = this.fb.nonNullable.group({ severity: ['Medium' as ExceptionSeverity, Validators.required] });
    this.statusForm = this.fb.nonNullable.group({ status: ['', Validators.required], note: [''] });
    this.noteForm = this.fb.nonNullable.group({ note: ['', [Validators.required, noWhitespaceValidator, trimmedMinLength(2)]] });
    this.resolveForm = this.fb.nonNullable.group({
      resolutionReason: ['', Validators.required],
      resolutionNotes: ['', [Validators.required, noWhitespaceValidator, trimmedMinLength(5)]]
    });
  }

  ngOnInit(): void {
    this.detail$.pipe(takeUntil(this.destroy$)).subscribe((detail) => {
      if (!detail) {
        return;
      }
      // Refresh assignment and priority fields when a different exception is opened or after a reload.
      if (this.loadedDetailId !== detail.exception.id) {
        this.loadedDetailId = detail.exception.id;
        this.statusForm.reset({ status: '', note: '' });
        this.noteForm.reset({ note: '' });
        this.resolveForm.reset({ resolutionReason: '', resolutionNotes: '' });
      }
      this.assignForm.patchValue({ analystId: detail.exception.assignedAnalystId ?? '' }, { emitEvent: false });
      this.priorityForm.patchValue({ severity: detail.exception.severity }, { emitEvent: false });
    });

    this.canOperate$.pipe(takeUntil(this.destroy$)).subscribe((canOperate) => {
      if (canOperate && this.analysts.length === 0) {
        this.userService
          .getAnalysts()
          .pipe(takeUntil(this.destroy$))
          .subscribe({ next: (users) => (this.analysts = users), error: () => (this.analysts = []) });
      }
    });

    this.route.paramMap.pipe(takeUntil(this.destroy$)).subscribe((params) => {
      this.exceptionId = params.get('id') ?? '';
      this.store.dispatch(loadException({ id: this.exceptionId }));
    });
  }

  isTerminal(status: string): boolean {
    return status === 'Resolved' || status === 'Rejected';
  }

  reload(): void {
    this.store.dispatch(loadException({ id: this.exceptionId }));
  }

  submitAssign(): void {
    const analystId = this.assignForm.getRawValue().analystId as string;
    if (!analystId) {
      return;
    }
    this.store.dispatch(assignException({ id: this.exceptionId, analystId }));
  }

  submitPriority(): void {
    const severity = this.priorityForm.getRawValue().severity as ExceptionSeverity;
    this.store.dispatch(updateExceptionSeverity({ id: this.exceptionId, severity }));
  }

  submitStatus(): void {
    if (this.statusForm.invalid) {
      this.statusForm.markAllAsTouched();
      return;
    }
    const value = this.statusForm.getRawValue() as { status: ExceptionStatus; note: string };
    this.store.dispatch(
      updateExceptionStatus({ id: this.exceptionId, status: value.status, note: value.note.trim() || undefined })
    );
    this.statusForm.reset({ status: '', note: '' });
  }

  submitNote(): void {
    if (this.noteForm.invalid) {
      this.noteForm.markAllAsTouched();
      return;
    }
    const note = (this.noteForm.getRawValue().note as string).trim();
    this.store.dispatch(addExceptionNote({ id: this.exceptionId, note }));
    this.noteForm.reset({ note: '' });
  }

  submitResolve(): void {
    if (this.resolveForm.invalid) {
      this.resolveForm.markAllAsTouched();
      return;
    }
    const value = this.resolveForm.getRawValue() as { resolutionReason: string; resolutionNotes: string };
    const data: ConfirmDialogData = {
      title: 'Resolve exception',
      message: `Mark this exception as Resolved with reason "${value.resolutionReason}"? This closes the exception and is recorded in the audit trail.`,
      confirmLabel: 'Resolve exception'
    };

    this.dialog
      .open(ConfirmDialogComponent, { data, width: '460px', autoFocus: false })
      .afterClosed()
      .pipe(takeUntil(this.destroy$))
      .subscribe((confirmed) => {
        if (confirmed) {
          this.store.dispatch(
            resolveException({
              id: this.exceptionId,
              resolutionReason: value.resolutionReason,
              resolutionNotes: value.resolutionNotes.trim()
            })
          );
          this.resolveForm.reset({ resolutionReason: '', resolutionNotes: '' });
        }
      });
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
    this.store.dispatch(clearExceptionDetail());
  }
}
