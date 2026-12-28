import { Component, Input } from '@angular/core';

@Component({
  selector: 'app-empty-state',
  template: `
    <div class="empty-state">
      <mat-icon class="empty-state__icon" aria-hidden="true">{{ icon }}</mat-icon>
      <h3>{{ title }}</h3>
      <p>{{ message }}</p>
      <ng-content></ng-content>
    </div>
  `,
  styles: [
    `
      .empty-state {
        display: flex;
        flex-direction: column;
        align-items: center;
        text-align: center;
        padding: 36px 16px;
        color: var(--muted);
      }
      .empty-state__icon {
        font-size: 36px;
        width: 36px;
        height: 36px;
        color: #9aa8b6;
      }
      h3 {
        margin: 8px 0 4px;
        font-size: 1rem;
        color: var(--navy);
        font-weight: 600;
      }
      p {
        margin: 0;
        max-width: 420px;
        font-size: 0.86rem;
      }
    `
  ]
})
export class EmptyStateComponent {
  @Input() icon = 'inbox';
  @Input() title = 'Nothing to show';
  @Input() message = '';
}
