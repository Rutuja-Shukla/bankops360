import { Component, Inject } from '@angular/core';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';

export interface ConfirmDialogData {
  title: string;
  message: string;
  confirmLabel?: string;
  cancelLabel?: string;
  tone?: 'primary' | 'warn';
}

/** Reusable confirmation dialog for sensitive actions (payment retries, resolutions, role changes). */
@Component({
  selector: 'app-confirm-dialog',
  template: `
    <h2 mat-dialog-title>{{ data.title }}</h2>
    <mat-dialog-content>
      <p class="confirm-message">{{ data.message }}</p>
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button type="button" class="btn btn--ghost" (click)="dialogRef.close(false)">{{ data.cancelLabel || 'Cancel' }}</button>
      <button type="button" class="btn" [class.btn--danger]="data.tone === 'warn'" [class.btn--primary]="data.tone !== 'warn'" (click)="dialogRef.close(true)">
        {{ data.confirmLabel || 'Confirm' }}
      </button>
    </mat-dialog-actions>
  `,
  styles: [
    `
      .confirm-message {
        margin: 0;
        color: var(--text);
        font-size: 0.9rem;
        line-height: 1.55;
        max-width: 460px;
      }
    `
  ]
})
export class ConfirmDialogComponent {
  constructor(
    public readonly dialogRef: MatDialogRef<ConfirmDialogComponent, boolean>,
    @Inject(MAT_DIALOG_DATA) public readonly data: ConfirmDialogData
  ) {}
}
