import { Component, EventEmitter, Input, OnChanges, OnDestroy, OnInit, Output, SimpleChanges } from '@angular/core';
import { Subject, Subscription } from 'rxjs';
import { debounceTime, distinctUntilChanged } from 'rxjs/operators';

/**
 * Search box that debounces typing with RxJS (debounceTime + distinctUntilChanged)
 * so the API is not called for every keystroke.
 */
@Component({
  selector: 'app-search-input',
  template: `
    <label class="search-input">
      <mat-icon aria-hidden="true">search</mat-icon>
      <input
        type="search"
        [value]="value"
        [placeholder]="placeholder"
        [attr.aria-label]="placeholder"
        (input)="onInput($event)"
        (keyup.enter)="emitNow()"
      />
    </label>
  `,
  styles: [
    `
      .search-input {
        display: flex;
        align-items: center;
        gap: 6px;
        border: 1px solid var(--border);
        border-radius: 8px;
        background: #fff;
        padding: 0 10px;
        height: 38px;
        min-width: 240px;
        flex: 1 1 240px;
        max-width: 380px;
      }
      .search-input:focus-within {
        border-color: var(--teal);
        box-shadow: 0 0 0 2px rgba(15, 118, 110, 0.14);
      }
      .search-input mat-icon {
        font-size: 18px;
        width: 18px;
        height: 18px;
        color: var(--muted);
      }
      input {
        border: 0;
        outline: 0;
        font: inherit;
        font-size: 0.86rem;
        width: 100%;
        background: transparent;
        color: var(--text);
      }
    `
  ]
})
export class SearchInputComponent implements OnInit, OnChanges, OnDestroy {
  @Input() value = '';
  @Input() placeholder = 'Search…';
  @Input() debounceMs = 350;
  @Output() searchChange = new EventEmitter<string>();

  private readonly term$ = new Subject<string>();
  private subscription?: Subscription;

  ngOnInit(): void {
    this.subscription = this.term$.pipe(debounceTime(this.debounceMs), distinctUntilChanged()).subscribe((term) => {
      this.searchChange.emit(term);
    });
  }

  ngOnChanges(changes: SimpleChanges): void {
    // The parent can reset the value (for example "Clear filters"); the bound value updates the input.
    if (changes['value']) {
      this.value = changes['value'].currentValue ?? '';
    }
  }

  ngOnDestroy(): void {
    this.subscription?.unsubscribe();
    this.term$.complete();
  }

  onInput(event: Event): void {
    this.value = (event.target as HTMLInputElement).value;
    this.term$.next(this.value.trim());
  }

  emitNow(): void {
    this.searchChange.emit(this.value.trim());
  }
}
