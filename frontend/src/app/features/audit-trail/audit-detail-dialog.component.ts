import { Component, Inject } from '@angular/core';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { AuditLog } from '../../core/models/models';

/** Read-only detail of a single audit record. */
@Component({
  selector: 'app-audit-detail-dialog',
  template: `
    <h2 mat-dialog-title>Audit record</h2>
    <mat-dialog-content>
      <div class="detail-grid">
        <div class="detail-item">
          <label>Audit ID</label>
          <div class="value mono small">{{ record.id }}</div>
        </div>
        <div class="detail-item">
          <label>Timestamp</label>
          <div class="value">{{ record.timestampUtc | date: 'dd MMM yyyy, HH:mm:ss' }} UTC</div>
        </div>
        <div class="detail-item">
          <label>Entity type</label>
          <div class="value">{{ record.entityType }}</div>
        </div>
        <div class="detail-item">
          <label>Entity ID</label>
          <div class="value mono small">{{ record.entityId }}</div>
        </div>
        <div class="detail-item">
          <label>Action</label>
          <div class="value">{{ record.action }}</div>
        </div>
        <div class="detail-item">
          <label>Performed by</label>
          <div class="value">{{ record.performedBy }}</div>
        </div>
        <div class="detail-item" *ngIf="record.previousValue">
          <label>Previous value</label>
          <div class="value">{{ record.previousValue }}</div>
        </div>
        <div class="detail-item" *ngIf="record.newValue">
          <label>New value</label>
          <div class="value">{{ record.newValue }}</div>
        </div>
      </div>
      <div class="description">
        <label>Description</label>
        <p>{{ record.description }}</p>
      </div>
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button type="button" class="btn" (click)="dialogRef.close()">Close</button>
    </mat-dialog-actions>
  `,
  styles: [
    `
      .detail-grid { grid-template-columns: repeat(2, minmax(0, 1fr)); }
      .description { margin-top: 16px; }
      .description label {
        display: block;
        font-size: 0.72rem;
        text-transform: uppercase;
        letter-spacing: 0.04em;
        color: var(--muted);
        font-weight: 600;
        margin-bottom: 4px;
      }
      .description p {
        margin: 0;
        font-size: 0.88rem;
        line-height: 1.55;
        background: #f8fafb;
        border: 1px solid var(--border);
        border-radius: 8px;
        padding: 10px 12px;
      }
    `
  ]
})
export class AuditDetailDialogComponent {
  constructor(
    public readonly dialogRef: MatDialogRef<AuditDetailDialogComponent>,
    @Inject(MAT_DIALOG_DATA) public readonly data: { record: AuditLog }
  ) {}

  get record(): AuditLog {
    return this.data.record;
  }
}
