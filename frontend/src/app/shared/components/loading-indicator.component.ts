import { Component, Input } from '@angular/core';

@Component({
  selector: 'app-loading-indicator',
  template: `
    <div class="loading" role="status" aria-live="polite">
      <mat-spinner [diameter]="diameter"></mat-spinner>
      <span *ngIf="message">{{ message }}</span>
    </div>
  `,
  styles: [
    `
      .loading {
        display: flex;
        align-items: center;
        justify-content: center;
        gap: 12px;
        padding: 28px 16px;
        color: var(--muted);
        font-size: 0.88rem;
      }
    `
  ]
})
export class LoadingIndicatorComponent {
  @Input() message = 'Loading…';
  @Input() diameter = 32;
}
