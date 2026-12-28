import { Component, Input } from '@angular/core';

export interface AuditTimelineItem {
  action: string;
  description: string;
  performedBy: string;
  timestampUtc: string;
  previousValue?: string | null;
  newValue?: string | null;
}

/** Timeline of audit trail records, used on the dashboard and in the exception history. */
@Component({
  selector: 'app-audit-timeline',
  template: `
    <ul class="audit-timeline" *ngIf="items.length > 0; else empty">
      <li *ngFor="let item of items">
        <span class="audit-timeline__dot" aria-hidden="true"></span>
        <div class="audit-timeline__content">
          <p class="audit-timeline__description">{{ item.description }}</p>
          <div class="audit-timeline__meta">
            <span class="audit-timeline__action">{{ item.action }}</span>
            <span>by {{ item.performedBy }}</span>
            <time>{{ item.timestampUtc | date: 'dd MMM yyyy, HH:mm' }} UTC</time>
          </div>
        </div>
      </li>
    </ul>
    <ng-template #empty><p class="audit-empty">No activity recorded yet.</p></ng-template>
  `,
  styles: [
    `
      .audit-timeline {
        list-style: none;
        margin: 0;
        padding: 0;
      }
      .audit-timeline li {
        position: relative;
        display: flex;
        gap: 12px;
        padding-bottom: 14px;
      }
      .audit-timeline li:not(:last-child)::before {
        content: '';
        position: absolute;
        left: 4px;
        top: 13px;
        bottom: 0;
        width: 1px;
        background: var(--border);
      }
      .audit-timeline__dot {
        flex: 0 0 9px;
        width: 9px;
        height: 9px;
        border-radius: 50%;
        background: var(--teal);
        margin-top: 5px;
      }
      .audit-timeline__description {
        margin: 0;
        font-size: 0.84rem;
        color: var(--text);
        line-height: 1.45;
      }
      .audit-timeline__meta {
        display: flex;
        flex-wrap: wrap;
        gap: 8px;
        margin-top: 3px;
        font-size: 0.72rem;
        color: var(--muted);
      }
      .audit-timeline__action {
        font-weight: 600;
        color: var(--navy-600);
      }
      .audit-empty {
        color: var(--muted);
        font-size: 0.86rem;
        margin: 0;
      }
    `
  ]
})
export class AuditTimelineComponent {
  @Input() items: AuditTimelineItem[] = [];
}
