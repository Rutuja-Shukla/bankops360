import { Component, Input, OnChanges, SimpleChanges } from '@angular/core';

export interface DonutSegment {
  label: string;
  value: number;
  color: string;
}

/** Dependency-free SVG donut chart with a legend, used for the payment status distribution. */
@Component({
  selector: 'app-donut-chart',
  template: `
    <div class="donut" *ngIf="total > 0; else empty">
      <div class="donut__graphic">
        <svg viewBox="0 0 120 120" role="img" [attr.aria-label]="ariaLabel">
          <circle cx="60" cy="60" r="45" fill="none" stroke="#e9eef2" stroke-width="16" />
          <circle
            *ngFor="let arc of arcs"
            cx="60"
            cy="60"
            r="45"
            fill="none"
            [attr.stroke]="arc.color"
            stroke-width="16"
            [attr.stroke-dasharray]="arc.dash"
            [attr.stroke-dashoffset]="arc.offset"
            transform="rotate(-90 60 60)"
          >
            <title>{{ arc.label }}: {{ arc.value }}</title>
          </circle>
        </svg>
        <div class="donut__center">
          <strong>{{ total }}</strong>
          <span>payments</span>
        </div>
      </div>
      <ul class="donut__legend">
        <li *ngFor="let item of segments">
          <span class="dot" [style.background]="item.color"></span>
          <span class="label">{{ item.label }}</span>
          <span class="value">{{ item.value }}</span>
        </li>
      </ul>
    </div>
    <ng-template #empty><p class="chart-empty">No payments yet.</p></ng-template>
  `,
  styles: [
    `
      .donut {
        display: flex;
        align-items: center;
        gap: 22px;
        flex-wrap: wrap;
      }
      .donut__graphic {
        position: relative;
        width: 170px;
        height: 170px;
        flex: 0 0 170px;
      }
      .donut__graphic svg {
        width: 100%;
        height: 100%;
      }
      .donut__center {
        position: absolute;
        inset: 0;
        display: flex;
        flex-direction: column;
        align-items: center;
        justify-content: center;
        pointer-events: none;
      }
      .donut__center strong {
        font-size: 1.35rem;
        color: var(--navy);
        line-height: 1.1;
      }
      .donut__center span {
        font-size: 0.72rem;
        color: var(--muted);
      }
      .donut__legend {
        list-style: none;
        margin: 0;
        padding: 0;
        flex: 1;
        min-width: 160px;
      }
      .donut__legend li {
        display: flex;
        align-items: center;
        gap: 8px;
        font-size: 0.82rem;
        padding: 5px 0;
        border-bottom: 1px dashed #edf1f4;
      }
      .donut__legend li:last-child {
        border-bottom: 0;
      }
      .dot {
        width: 9px;
        height: 9px;
        border-radius: 50%;
        flex: 0 0 9px;
      }
      .label {
        flex: 1;
        color: var(--text);
      }
      .value {
        font-weight: 600;
        color: var(--navy);
        font-variant-numeric: tabular-nums;
      }
      .chart-empty {
        color: var(--muted);
        font-size: 0.86rem;
        margin: 0;
      }
    `
  ]
})
export class DonutChartComponent implements OnChanges {
  @Input() segments: DonutSegment[] = [];
  @Input() ariaLabel = 'Distribution chart';

  total = 0;
  arcs: { label: string; value: number; color: string; dash: string; offset: number }[] = [];

  ngOnChanges(changes: SimpleChanges): void {
    if (changes['segments']) {
      this.recalculate();
    }
  }

  private recalculate(): void {
    this.total = this.segments.reduce((sum, s) => sum + s.value, 0);
    const circumference = 2 * Math.PI * 45;
    let running = 0;
    this.arcs = this.segments
      .filter((s) => s.value > 0)
      .map((segment) => {
        const portion = this.total > 0 ? (segment.value / this.total) * circumference : 0;
        const arc = {
          label: segment.label,
          value: segment.value,
          color: segment.color,
          dash: `${portion} ${circumference - portion}`,
          offset: -running
        };
        running += portion;
        return arc;
      });
  }
}
