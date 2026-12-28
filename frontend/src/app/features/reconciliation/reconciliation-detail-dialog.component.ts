import { Component, Inject, OnInit } from '@angular/core';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { ReconciliationService } from '../../core/services/api-services';
import { ReconciliationDetail } from '../../core/models/models';
import { enumLabel } from '../../core/utils/format';

/** Read-only detail dialog for one reconciliation result, its settlement record and internal transaction. */
@Component({
  selector: 'app-reconciliation-detail-dialog',
  template: `
    <h2 mat-dialog-title>Reconciliation result</h2>
    <mat-dialog-content>
      <p class="loading-text" *ngIf="loading">Loading…</p>
      <p class="loading-text" *ngIf="error">{{ error }}</p>
      <ng-container *ngIf="detail as d">
        <div class="status-row">
          <app-status-badge [status]="d.result.status" kind="reconciliation" [resolved]="d.result.isResolved"></app-status-badge>
          <span class="mono">{{ d.result.transactionReference }}</span>
        </div>
        <p class="description">{{ d.result.description }}</p>

        <h3>Reconciliation result</h3>
        <div class="detail-grid">
          <div class="detail-item"><label>Status</label><div class="value">{{ enumLabel(d.result.status) }}</div></div>
          <div class="detail-item"><label>Import batch</label><div class="value mono small">{{ d.result.importBatchId }}</div></div>
          <div class="detail-item"><label>Internal amount</label><div class="value">{{ d.result.internalAmount !== null ? (d.result.internalAmount | money: d.result.currency) : '—' }}</div></div>
          <div class="detail-item"><label>Settlement amount</label><div class="value">{{ d.result.settlementAmount !== null ? (d.result.settlementAmount | money: d.result.currency) : '—' }}</div></div>
          <div class="detail-item"><label>Difference</label><div class="value">{{ d.result.amountDifference !== null ? (d.result.amountDifference | money: d.result.currency) : '—' }}</div></div>
          <div class="detail-item"><label>Resolved</label><div class="value">{{ d.result.isResolved ? (d.result.resolvedBy + ', ' + (d.result.resolvedAtUtc | date: 'dd MMM yyyy, HH:mm')) : 'No' }}</div></div>
        </div>
        <p class="notes" *ngIf="d.result.resolutionNotes"><strong>Resolution notes:</strong> {{ d.result.resolutionNotes }}</p>

        <h3>Settlement record</h3>
        <ng-container *ngIf="d.settlementRecord as s; else noSettlement">
          <div class="detail-grid">
            <div class="detail-item"><label>Settlement ID</label><div class="value mono">{{ s.settlementId }}</div></div>
            <div class="detail-item"><label>External reference</label><div class="value mono">{{ s.externalReference }}</div></div>
            <div class="detail-item"><label>Amount</label><div class="value">{{ s.amount | money: s.currency }}</div></div>
            <div class="detail-item"><label>Settlement date</label><div class="value">{{ s.settlementDateUtc | date: 'dd MMM yyyy' }}</div></div>
            <div class="detail-item"><label>Status</label><div class="value">{{ s.status }}</div></div>
            <div class="detail-item"><label>Source system</label><div class="value">{{ s.sourceSystem }} (row {{ s.sourceRowNumber }})</div></div>
          </div>
        </ng-container>
        <ng-template #noSettlement><p class="muted small">No settlement record is linked. This is a missing settlement record case.</p></ng-template>

        <h3>Internal transaction</h3>
        <ng-container *ngIf="d.transaction as t; else noTransaction">
          <div class="detail-grid">
            <div class="detail-item"><label>Reference</label><div class="value mono">{{ t.referenceNumber }}</div></div>
            <div class="detail-item"><label>Amount</label><div class="value">{{ t.amount | money: t.currency }}</div></div>
            <div class="detail-item"><label>Status</label><div class="value"><app-status-badge [status]="t.status" kind="payment"></app-status-badge></div></div>
            <div class="detail-item"><label>Type</label><div class="value">{{ enumLabel(t.paymentType) }}</div></div>
            <div class="detail-item"><label>Customer reference</label><div class="value mono">{{ t.customerReference }}</div></div>
            <div class="detail-item"><label>Transaction date</label><div class="value">{{ t.transactionDateUtc | date: 'dd MMM yyyy, HH:mm' }} UTC</div></div>
          </div>
        </ng-container>
        <ng-template #noTransaction><p class="muted small">No internal transaction was found for this settlement record.</p></ng-template>
      </ng-container>
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button type="button" class="btn" (click)="dialogRef.close()">Close</button>
    </mat-dialog-actions>
  `,
  styles: [
    `
      .loading-text { color: var(--muted); font-size: 0.86rem; }
      .status-row { display: flex; align-items: center; gap: 10px; flex-wrap: wrap; }
      .description { margin: 10px 0 6px; font-size: 0.88rem; line-height: 1.5; }
      h3 { margin: 16px 0 8px; font-size: 0.82rem; text-transform: uppercase; letter-spacing: 0.04em; color: var(--muted); }
      .notes { margin: 10px 0 0; font-size: 0.84rem; background: #f1f8f4; border: 1px solid #c6e3d3; border-radius: 8px; padding: 9px 11px; }
      .detail-grid { grid-template-columns: repeat(2, minmax(0, 1fr)); }
    `
  ]
})
export class ReconciliationDetailDialogComponent implements OnInit {
  readonly enumLabel = enumLabel;
  detail: ReconciliationDetail | null = null;
  loading = true;
  error: string | null = null;

  constructor(
    public readonly dialogRef: MatDialogRef<ReconciliationDetailDialogComponent>,
    @Inject(MAT_DIALOG_DATA) public readonly data: { id: string },
    private readonly reconciliationService: ReconciliationService
  ) {}

  ngOnInit(): void {
    this.reconciliationService.getById(this.data.id).subscribe({
      next: (detail) => {
        this.detail = detail;
        this.loading = false;
      },
      error: () => {
        this.loading = false;
        this.error = 'Could not load the reconciliation detail.';
      }
    });
  }
}
