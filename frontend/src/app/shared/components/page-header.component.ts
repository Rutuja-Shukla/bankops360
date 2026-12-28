import { Component, Input } from '@angular/core';

@Component({
  selector: 'app-page-header',
  template: `
    <header class="page-header">
      <div>
        <h1 class="page-title">{{ title }}</h1>
        <p class="page-subtitle" *ngIf="subtitle">{{ subtitle }}</p>
      </div>
      <div class="page-actions">
        <ng-content></ng-content>
      </div>
    </header>
  `,
  styles: [
    `
      .page-header {
        display: flex;
        align-items: flex-start;
        justify-content: space-between;
        gap: 16px;
        flex-wrap: wrap;
        margin-bottom: 20px;
      }
      .page-title {
        margin: 0;
        font-size: 1.45rem;
        font-weight: 600;
        color: var(--navy);
        letter-spacing: -0.01em;
      }
      .page-subtitle {
        margin: 4px 0 0;
        color: var(--muted);
        font-size: 0.875rem;
        max-width: 720px;
      }
      .page-actions {
        display: flex;
        align-items: center;
        gap: 8px;
        flex-wrap: wrap;
      }
    `
  ]
})
export class PageHeaderComponent {
  @Input() title = '';
  @Input() subtitle = '';
}
