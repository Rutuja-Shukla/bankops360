import { Component, Input } from '@angular/core';

/** Colour-coded exception severity indicator. */
@Component({
  selector: 'app-severity-badge',
  template: `<span class="severity" [ngClass]="severityClass"><mat-icon aria-hidden="true">priority_high</mat-icon>{{ severity }}</span>`,
  styles: [
    `
      .severity {
        display: inline-flex;
        align-items: center;
        gap: 2px;
        padding: 2px 9px 2px 5px;
        border-radius: 6px;
        font-size: 0.74rem;
        font-weight: 600;
        white-space: nowrap;
        border: 1px solid transparent;
      }
      .severity mat-icon {
        font-size: 14px;
        width: 14px;
        height: 14px;
      }
      .severity--critical { background: #7a1610; color: #ffffff; border-color: #7a1610; }
      .severity--high { background: #fdeceb; color: #a41c14; border-color: #f5c6c2; }
      .severity--medium { background: #fff4e5; color: #93480a; border-color: #f6d9ae; }
      .severity--low { background: #eef1f4; color: #475467; border-color: #d9dfe6; }
    `
  ]
})
export class SeverityBadgeComponent {
  @Input() severity = 'Low';

  get severityClass(): string {
    return `severity--${this.severity.toLowerCase()}`;
  }
}
