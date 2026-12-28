import { Component, Inject } from '@angular/core';
import { FormBuilder, FormGroup, Validators } from '@angular/forms';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { ReconciliationResult } from '../../core/models/models';
import { enumLabel } from '../../core/utils/format';
import { noWhitespaceValidator, trimmedMinLength } from '../../shared/validators/form-validators';

/** Dialog for resolving a reconciliation discrepancy with mandatory notes. Closes with the notes text. */
@Component({
  selector: 'app-reconciliation-resolve-dialog',
  template: `
    <h2 mat-dialog-title>Resolve discrepancy</h2>
    <mat-dialog-content>
      <p class="summary">
        <strong>{{ data.result.transactionReference }}</strong> ·
        <app-status-badge [status]="data.result.status" kind="reconciliation"></app-status-badge>
      </p>
      <p class="description">{{ data.result.description }}</p>

      <form [formGroup]="form" (ngSubmit)="submit()" novalidate>
        <label class="field">
          <span>Resolution notes</span>
          <textarea
            formControlName="resolutionNotes"
            rows="4"
            placeholder="For example: confirmed with the clearing desk that a fee explains the difference."
            aria-label="Resolution notes"
          ></textarea>
          <small class="error" *ngIf="form.get('resolutionNotes')?.touched && form.get('resolutionNotes')?.invalid">
            Enter resolution notes of at least 5 characters.
          </small>
        </label>
      </form>
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button type="button" class="btn btn--ghost" (click)="dialogRef.close()">Cancel</button>
      <button type="button" class="btn btn--primary" [disabled]="form.invalid" (click)="submit()">Mark as resolved</button>
    </mat-dialog-actions>
  `,
  styles: [
    `
      .summary { display: flex; align-items: center; gap: 8px; margin: 0 0 6px; font-size: 0.88rem; flex-wrap: wrap; }
      .description { margin: 0 0 14px; font-size: 0.84rem; color: var(--muted); line-height: 1.5; }
      .field textarea {
        width: 100%;
        border: 1px solid var(--border);
        border-radius: 8px;
        padding: 8px 10px;
        font: inherit;
        font-size: 0.88rem;
        resize: vertical;
        margin-top: 4px;
      }
      .error { color: var(--danger); font-size: 0.76rem; }
    `
  ]
})
export class ReconciliationResolveDialogComponent {
  readonly form: FormGroup;

  constructor(
    public readonly dialogRef: MatDialogRef<ReconciliationResolveDialogComponent, string>,
    @Inject(MAT_DIALOG_DATA) public readonly data: { result: ReconciliationResult },
    private readonly fb: FormBuilder
  ) {
    this.form = this.fb.nonNullable.group({
      resolutionNotes: ['', [Validators.required, noWhitespaceValidator, trimmedMinLength(5)]]
    });
  }

  submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    this.dialogRef.close((this.form.getRawValue().resolutionNotes as string).trim());
  }
}
