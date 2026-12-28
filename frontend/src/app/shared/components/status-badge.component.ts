import { Component, Input } from '@angular/core';
import { enumLabel } from '../../core/utils/format';

export type BadgeKind = 'payment' | 'exception' | 'reconciliation' | 'retry';

/** Colour-coded status badge used for payment, exception, reconciliation and retry statuses. */
@Component({
  selector: 'app-status-badge',
  template: `<span class="badge" [ngClass]="badgeClass">{{ label }}</span>`,
  styles: [
    `
      .badge {
        display: inline-flex;
        align-items: center;
        gap: 5px;
        padding: 2px 9px;
        border-radius: 999px;
        font-size: 0.74rem;
        font-weight: 600;
        line-height: 1.5;
        white-space: nowrap;
        border: 1px solid transparent;
      }
      .badge::before {
        content: '';
        width: 6px;
        height: 6px;
        border-radius: 50%;
        background: currentColor;
      }
      .badge--success { background: #e7f5ee; color: #05603a; border-color: #bfe5d2; }
      .badge--danger { background: #fdeceb; color: #a41c14; border-color: #f5c6c2; }
      .badge--warning { background: #fff4e5; color: #93480a; border-color: #f6d9ae; }
      .badge--info { background: #e8f1fd; color: #1a4fa3; border-color: #c3d8f7; }
      .badge--neutral { background: #eef1f4; color: #475467; border-color: #d9dfe6; }
    `
  ]
})
export class StatusBadgeComponent {
  @Input() status = '';
  @Input() kind: BadgeKind = 'payment';
  /** Reconciliation results show "Resolved" once a discrepancy has been manually resolved. */
  @Input() resolved = false;

  get label(): string {
    if (this.kind === 'reconciliation' && this.resolved && this.status !== 'Matched') {
      return 'Resolved';
    }
    return enumLabel(this.status);
  }

  get badgeClass(): string {
    if (this.kind === 'reconciliation' && this.resolved && this.status !== 'Matched') {
      return 'badge--success';
    }
    return `badge--${this.toneFor(this.status)}`;
  }

  private toneFor(status: string): 'success' | 'danger' | 'warning' | 'info' | 'neutral' {
    const tones: Record<string, 'success' | 'danger' | 'warning' | 'info' | 'neutral'> = {
      // payments
      Completed: 'success',
      Pending: 'info',
      Failed: 'danger',
      UnderReview: 'warning',
      Reversed: 'neutral',
      // exceptions
      Open: 'danger',
      Assigned: 'info',
      Investigating: 'warning',
      PendingApproval: 'warning',
      Resolved: 'success',
      Rejected: 'neutral',
      // reconciliation
      Matched: 'success',
      AmountMismatch: 'danger',
      MissingInternalTransaction: 'danger',
      MissingSettlementRecord: 'warning',
      PendingReview: 'warning',
      // retries
      Succeeded: 'success'
    };
    return tones[status] ?? 'neutral';
  }
}
