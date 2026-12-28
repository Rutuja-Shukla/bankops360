import { Component, OnDestroy, OnInit } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { MatDialog } from '@angular/material/dialog';
import { Store } from '@ngrx/store';
import { Subject } from 'rxjs';
import { takeUntil } from 'rxjs/operators';
import { AppState } from '../../../store/app/app.state';
import { selectCanOperate } from '../../../store/auth/auth.reducer';
import {
  EXCEPTION_CATEGORIES,
  EXCEPTION_SEVERITIES,
  EXCEPTION_STATUSES,
  ExceptionCategory,
  ExceptionQuery,
  ExceptionSeverity,
  ExceptionStatus
} from '../../../core/models/models';
import { enumLabel } from '../../../core/utils/format';
import {
  defaultExceptionQuery,
  selectExceptionQuery,
  selectExceptions,
  selectExceptionsError,
  selectExceptionsLoading,
  selectExceptionsTotal
} from '../../../store/exceptions/exceptions.reducer';
import { loadExceptions, setExceptionQuery } from '../../../store/exceptions/exceptions.actions';
import { ExceptionCreateDialogComponent } from '../exception-create-dialog/exception-create-dialog.component';

/** Payment exception list with filters and the workflow entry points. */
@Component({
  selector: 'app-exception-list',
  templateUrl: './exception-list.component.html',
  styleUrls: ['./exception-list.component.scss']
})
export class ExceptionListComponent implements OnInit, OnDestroy {
  readonly items$ = this.store.select(selectExceptions);
  readonly total$ = this.store.select(selectExceptionsTotal);
  readonly loading$ = this.store.select(selectExceptionsLoading);
  readonly error$ = this.store.select(selectExceptionsError);
  readonly query$ = this.store.select(selectExceptionQuery);
  readonly canOperate$ = this.store.select(selectCanOperate);

  readonly statuses = EXCEPTION_STATUSES;
  readonly categories = EXCEPTION_CATEGORIES;
  readonly severities = EXCEPTION_SEVERITIES;
  readonly enumLabel = enumLabel;
  readonly sortOptions = [
    { value: 'createdAt|desc', label: 'Newest first' },
    { value: 'createdAt|asc', label: 'Oldest first' },
    { value: 'severity|asc', label: 'Priority: critical first' },
    { value: 'severity|desc', label: 'Priority: low first' },
    { value: 'status|asc', label: 'Status' }
  ];

  private readonly destroy$ = new Subject<void>();

  constructor(
    private readonly store: Store<AppState>,
    private readonly route: ActivatedRoute,
    private readonly dialog: MatDialog
  ) {}

  ngOnInit(): void {
    this.route.queryParamMap.pipe(takeUntil(this.destroy$)).subscribe((params) => {
      const changes: Partial<ExceptionQuery> = {};
      const status = params.get('status');
      if (status && (this.statuses as string[]).includes(status)) {
        changes.status = status as ExceptionStatus;
      }
      if (params.get('openOnly') === 'true') {
        changes.openOnly = true;
      }
      const severity = params.get('severity');
      if (severity && (this.severities as string[]).includes(severity)) {
        changes.severity = severity as ExceptionSeverity;
      }
      this.store.dispatch(setExceptionQuery({ changes: { ...changes, page: 1 } }));
    });
  }

  onSearch(search: string): void {
    this.store.dispatch(setExceptionQuery({ changes: { search, page: 1 } }));
  }

  onFilter(field: 'status' | 'category' | 'severity' | 'scope', event: Event): void {
    const value = (event.target as HTMLSelectElement).value;
    if (field === 'scope') {
      this.store.dispatch(setExceptionQuery({ changes: { openOnly: value === 'open' ? true : value === 'closed' ? false : undefined, page: 1 } }));
    } else if (field === 'category') {
      this.store.dispatch(setExceptionQuery({ changes: { category: value as ExceptionCategory | '', page: 1 } }));
    } else if (field === 'severity') {
      this.store.dispatch(setExceptionQuery({ changes: { severity: value as ExceptionSeverity | '', page: 1 } }));
    } else {
      this.store.dispatch(setExceptionQuery({ changes: { status: value as ExceptionStatus | '', openOnly: undefined, page: 1 } }));
    }
  }

  onSortChange(event: Event): void {
    const [sortBy, sortOrder] = (event.target as HTMLSelectElement).value.split('|');
    this.store.dispatch(setExceptionQuery({ changes: { sortBy, sortOrder: sortOrder as 'asc' | 'desc', page: 1 } }));
  }

  clearFilters(): void {
    this.store.dispatch(setExceptionQuery({ changes: { ...defaultExceptionQuery } }));
  }

  onPageChange(page: number): void {
    this.store.dispatch(setExceptionQuery({ changes: { page } }));
  }

  onPageSizeChange(pageSize: number): void {
    this.store.dispatch(setExceptionQuery({ changes: { pageSize, page: 1 } }));
  }

  reload(): void {
    this.store.dispatch(loadExceptions());
  }

  openCreateDialog(): void {
    this.dialog.open(ExceptionCreateDialogComponent, { width: '600px', autoFocus: false, disableClose: false });
  }

  scopeValue(query: ExceptionQuery): string {
    if (query.openOnly === true) {
      return 'open';
    }
    if (query.openOnly === false) {
      return 'closed';
    }
    return '';
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }
}
