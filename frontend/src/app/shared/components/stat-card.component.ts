import { Component, Input } from '@angular/core';

@Component({
  selector: 'app-stat-card',
  template: `
    <div class="stat-card" [class.stat-card--loading]="loading">
      <div class="stat-card__head">
        <span class="stat-card__label">{{ label }}</span>
        <span class="stat-card__icon" [class]="'stat-card__icon stat-card__icon--' + tone">
          <mat-icon aria-hidden="true">{{ icon }}</mat-icon>
        </span>
      </div>
      <div class="stat-card__value">
        <ng-container *ngIf="!loading; else loadingTpl">{{ value }}</ng-container>
      </div>
      <div class="stat-card__hint" *ngIf="hint && !loading">{{ hint }}</div>
      <ng-template #loadingTpl><span class="skeleton skeleton--value"></span></ng-template>
    </div>
  `,
  styles: [
    `
      .stat-card {
        background: var(--surface);
        border: 1px solid var(--border);
        border-radius: var(--radius);
        padding: 16px 18px;
        box-shadow: var(--shadow-sm);
        min-height: 118px;
      }
      .stat-card__head {
        display: flex;
        justify-content: space-between;
        align-items: center;
        gap: 8px;
      }
      .stat-card__label {
        font-size: 0.78rem;
        font-weight: 500;
        color: var(--muted);
        text-transform: uppercase;
        letter-spacing: 0.04em;
      }
      .stat-card__icon {
        display: inline-flex;
        align-items: center;
        justify-content: center;
        width: 32px;
        height: 32px;
        border-radius: 8px;
        background: #eef3f6;
        color: var(--navy);
      }
      .stat-card__icon mat-icon {
        font-size: 18px;
        width: 18px;
        height: 18px;
      }
      .stat-card__icon--success {
        background: #e7f5ee;
        color: var(--success);
      }
      .stat-card__icon--danger {
        background: #fdeceb;
        color: var(--danger);
      }
      .stat-card__icon--warning {
        background: #fff4e5;
        color: var(--warning);
      }
      .stat-card__icon--teal {
        background: #e4f4f1;
        color: var(--teal);
      }
      .stat-card__value {
        font-size: 1.6rem;
        font-weight: 700;
        color: var(--navy);
        margin-top: 8px;
        line-height: 1.2;
        font-variant-numeric: tabular-nums;
      }
      .stat-card__hint {
        font-size: 0.78rem;
        color: var(--muted);
        margin-top: 4px;
      }
      .skeleton--value {
        display: inline-block;
        width: 90px;
        height: 24px;
        border-radius: 6px;
        background: linear-gradient(90deg, #eef1f4 25%, #f7f9fa 50%, #eef1f4 75%);
        background-size: 200% 100%;
        animation: shimmer 1.2s infinite;
      }
      @keyframes shimmer {
        0% { background-position: 200% 0; }
        100% { background-position: -200% 0; }
      }
    `
  ]
})
export class StatCardComponent {
  @Input() label = '';
  @Input() value: string | number | null = '';
  @Input() hint = '';
  @Input() icon = 'insights';
  @Input() tone: 'default' | 'success' | 'danger' | 'warning' | 'teal' = 'default';
  @Input() loading = false;
}
