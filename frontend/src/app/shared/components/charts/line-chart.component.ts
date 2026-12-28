import { Component, Input, OnChanges, SimpleChanges } from '@angular/core';

export interface LineChartPoint {
  label: string;
  value: number;
}

/** Dependency-free SVG line chart used for the transaction volume and value trends. */
@Component({
  selector: 'app-line-chart',
  template: `
    <div class="line-chart" *ngIf="points.length > 0; else empty">
      <div class="line-chart__top">
        <span class="line-chart__max">Max: {{ maxValue | number: '1.0-2' }}</span>
        <span class="line-chart__unit">{{ unit }}</span>
      </div>
      <svg viewBox="0 0 600 160" preserveAspectRatio="none" role="img" [attr.aria-label]="ariaLabel">
        <line x1="0" y1="20" x2="600" y2="20" class="grid" />
        <line x1="0" y1="80" x2="600" y2="80" class="grid" />
        <line x1="0" y1="140" x2="600" y2="140" class="axis" />
        <path [attr.d]="areaPath" [attr.fill]="fill" opacity="0.14" />
        <polyline [attr.points]="polyline" fill="none" [attr.stroke]="color" stroke-width="2.5" stroke-linejoin="round" stroke-linecap="round" />
        <circle *ngFor="let dot of dots" [attr.cx]="dot.x" [attr.cy]="dot.y" r="3" [attr.fill]="color">
          <title>{{ dot.label }}: {{ dot.value }}</title>
        </circle>
      </svg>
      <div class="line-chart__labels">
        <span>{{ points[0].label }}</span>
        <span>{{ points[middleIndex].label }}</span>
        <span>{{ points[points.length - 1].label }}</span>
      </div>
    </div>
    <ng-template #empty><p class="chart-empty">No data for this period.</p></ng-template>
  `,
  styles: [
    `
      .line-chart { width: 100%; }
      .line-chart__top {
        display: flex;
        justify-content: space-between;
        font-size: 0.74rem;
        color: var(--muted);
        margin-bottom: 2px;
      }
      svg { width: 100%; height: 170px; display: block; }
      .grid { stroke: #e7ecf1; stroke-width: 1; stroke-dasharray: 4 4; }
      .axis { stroke: #d5dde5; stroke-width: 1; }
      .line-chart__labels {
        display: flex;
        justify-content: space-between;
        font-size: 0.72rem;
        color: var(--muted);
        margin-top: 4px;
      }
      .chart-empty { color: var(--muted); font-size: 0.86rem; margin: 0; }
    `
  ]
})
export class LineChartComponent implements OnChanges {
  @Input() points: LineChartPoint[] = [];
  @Input() color = '#0f766e';
  @Input() unit = '';
  @Input() ariaLabel = 'Trend chart';

  polyline = '';
  areaPath = '';
  dots: { x: number; y: number; label: string; value: number }[] = [];
  maxValue = 0;

  get fill(): string {
    return this.color;
  }

  get middleIndex(): number {
    return Math.floor((this.points.length - 1) / 2);
  }

  ngOnChanges(changes: SimpleChanges): void {
    if (changes['points']) {
      this.recalculate();
    }
  }

  private recalculate(): void {
    const values = this.points.map((p) => p.value);
    this.maxValue = Math.max(...values, 0);
    const count = this.points.length;
    if (count === 0) {
      this.polyline = '';
      this.areaPath = '';
      this.dots = [];
      return;
    }

    const width = 600;
    const top = 16;
    const bottom = 140;
    const span = bottom - top;
    this.dots = this.points.map((point, index) => {
      const x = count === 1 ? width / 2 : (index / (count - 1)) * width;
      const ratio = this.maxValue > 0 ? point.value / this.maxValue : 0;
      const y = bottom - ratio * span;
      return { x: Math.round(x * 100) / 100, y: Math.round(y * 100) / 100, label: point.label, value: point.value };
    });

    this.polyline = this.dots.map((d) => `${d.x},${d.y}`).join(' ');
    const first = this.dots[0];
    const last = this.dots[this.dots.length - 1];
    this.areaPath = `M ${first.x} ${bottom} L ${this.dots.map((d) => `${d.x} ${d.y}`).join(' L ')} L ${last.x} ${bottom} Z`;
  }
}
