import { Component, Input } from '@angular/core';
import { TransactionHistory } from '../../core/models/models';

/** Vertical lifecycle timeline for a payment transaction. */
@Component({
  selector: 'app-transaction-timeline',
  template: `
    <ol class="timeline" *ngIf="events.length > 0; else empty">
      <li class="timeline__item" *ngFor="let event of events">
        <span class="timeline__dot" [ngClass]="'timeline__dot--' + tone(event.toStatus)" aria-hidden="true"></span>
        <div class="timeline__body">
          <div class="timeline__head">
            <span class="timeline__transition">
              <ng-container *ngIf="event.fromStatus">{{ event.fromStatus }} → </ng-container>
              <app-status-badge [status]="event.toStatus" kind="payment"></app-status-badge>
            </span>
            <time class="timeline__time">{{ event.changedAtUtc | date: 'dd MMM yyyy, HH:mm' }} UTC</time>
          </div>
          <p class="timeline__reason">{{ event.reason }}</p>
          <span class="timeline__actor">Changed by {{ event.changedBy }}</span>
        </div>
      </li>
    </ol>
    <ng-template #empty><p class="timeline-empty">No lifecycle events have been recorded.</p></ng-template>
  `,
  styles: [
    `
      .timeline {
        list-style: none;
        margin: 0;
        padding: 0;
      }
      .timeline__item {
        position: relative;
        display: flex;
        gap: 12px;
        padding-bottom: 18px;
      }
      .timeline__item:not(:last-child)::before {
        content: '';
        position: absolute;
        left: 5px;
        top: 14px;
        bottom: 0;
        width: 1px;
        background: var(--border);
      }
      .timeline__dot {
        flex: 0 0 11px;
        width: 11px;
        height: 11px;
        border-radius: 50%;
        margin-top: 4px;
        background: #98a2b3;
        border: 2px solid #fff;
        box-shadow: 0 0 0 1px #cbd5e1;
      }
      .timeline__dot--Completed { background: #067647; box-shadow: 0 0 0 1px #067647; }
      .timeline__dot--Failed { background: #b42318; box-shadow: 0 0 0 1px #b42318; }
      .timeline__dot--Pending { background: #175cd3; box-shadow: 0 0 0 1px #175cd3; }
      .timeline__dot--UnderReview { background: #b54708; box-shadow: 0 0 0 1px #b54708; }
      .timeline__head {
        display: flex;
        align-items: center;
        justify-content: space-between;
        gap: 10px;
        flex-wrap: wrap;
      }
      .timeline__transition {
        font-size: 0.82rem;
        color: var(--muted);
        display: inline-flex;
        align-items: center;
        gap: 4px;
      }
      .timeline__time {
        font-size: 0.76rem;
        color: var(--muted);
        white-space: nowrap;
      }
      .timeline__reason {
        margin: 4px 0 2px;
        font-size: 0.86rem;
        color: var(--text);
      }
      .timeline__actor {
        font-size: 0.76rem;
        color: var(--muted);
      }
      .timeline-empty {
        color: var(--muted);
        font-size: 0.86rem;
        margin: 0;
      }
    `
  ]
})
export class TransactionTimelineComponent {
  @Input() events: TransactionHistory[] = [];

  tone(status: string): string {
    return ['Completed', 'Failed', 'Pending', 'UnderReview'].includes(status) ? status : 'Other';
  }
}
