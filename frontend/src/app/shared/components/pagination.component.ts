import { Component, EventEmitter, Input, OnChanges, Output } from '@angular/core';

/** Server-side pagination control. Emits a new page number or page size. */
@Component({
  selector: 'app-pagination',
  template: `
    <div class="pagination" *ngIf="totalCount > 0">
      <span class="pagination__summary">
        Showing {{ from }}–{{ to }} of {{ totalCount }} · Page {{ page }} of {{ totalPages }}
      </span>
      <div class="pagination__controls">
        <label class="pagination__size">
          Rows
          <select [value]="pageSize" (change)="onPageSizeChange($event)" aria-label="Rows per page">
            <option *ngFor="let size of pageSizes" [value]="size">{{ size }}</option>
          </select>
        </label>
        <button type="button" class="btn btn--ghost btn--sm" [disabled]="page <= 1" (click)="goTo(page - 1)" aria-label="Previous page">
          <mat-icon>chevron_left</mat-icon>
        </button>
        <button type="button" class="btn btn--ghost btn--sm" [disabled]="page >= totalPages" (click)="goTo(page + 1)" aria-label="Next page">
          <mat-icon>chevron_right</mat-icon>
        </button>
      </div>
    </div>
  `,
  styles: [
    `
      .pagination {
        display: flex;
        align-items: center;
        justify-content: space-between;
        gap: 12px;
        flex-wrap: wrap;
        padding: 12px 16px;
        border-top: 1px solid var(--border);
        font-size: 0.82rem;
        color: var(--muted);
      }
      .pagination__controls {
        display: flex;
        align-items: center;
        gap: 8px;
      }
      .pagination__size {
        display: inline-flex;
        align-items: center;
        gap: 6px;
      }
      .pagination__size select {
        border: 1px solid var(--border);
        border-radius: 6px;
        padding: 4px 6px;
        background: #fff;
        color: var(--text);
        font-size: 0.82rem;
      }
      .btn--sm {
        padding: 4px 6px;
        min-width: 30px;
        height: 30px;
      }
      .btn--sm mat-icon {
        font-size: 20px;
        width: 20px;
        height: 20px;
      }
    `
  ]
})
export class PaginationComponent implements OnChanges {
  @Input() page = 1;
  @Input() pageSize = 10;
  @Input() totalCount = 0;
  @Output() pageChange = new EventEmitter<number>();
  @Output() pageSizeChange = new EventEmitter<number>();

  readonly pageSizes = [10, 20, 50];

  get totalPages(): number {
    return Math.max(1, Math.ceil(this.totalCount / this.pageSize));
  }

  get from(): number {
    return this.totalCount === 0 ? 0 : (this.page - 1) * this.pageSize + 1;
  }

  get to(): number {
    return Math.min(this.page * this.pageSize, this.totalCount);
  }

  ngOnChanges(): void {
    // No derived state to recompute beyond the getters.
  }

  goTo(page: number): void {
    if (page >= 1 && page <= this.totalPages && page !== this.page) {
      this.pageChange.emit(page);
    }
  }

  onPageSizeChange(event: Event): void {
    const size = Number((event.target as HTMLSelectElement).value);
    if (size > 0) {
      this.pageSizeChange.emit(size);
    }
  }
}
