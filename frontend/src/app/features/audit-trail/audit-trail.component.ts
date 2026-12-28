import { Component, OnDestroy, OnInit } from '@angular/core';
import { MatDialog } from '@angular/material/dialog';
import { Subject } from 'rxjs';
import { takeUntil } from 'rxjs/operators';
import { AuditService } from '../../core/services/api-services';
import { AuditLog } from '../../core/models/models';
import { enumLabel } from '../../core/utils/format';
import { AuditDetailDialogComponent } from './audit-detail-dialog.component';

/** Read-only audit trail. The API exposes no update or delete endpoint for audit records. */
@Component({
  selector: 'app-audit-trail',
  templateUrl: './audit-trail.component.html',
  styleUrls: ['./audit-trail.component.scss']
})
export class AuditTrailComponent implements OnInit, OnDestroy {
  readonly entityTypes = [
    'Transaction',
    'PaymentException',
    'PaymentRetryAttempt',
    'ReconciliationResult',
    'ReconciliationBatch',
    'SettlementImport',
    'ApplicationUser'
  ];
  readonly actions = [
    'LoginSucceeded',
    'LoginFailed',
    'Logout',
    'UserCreated',
    'UserRoleChanged',
    'TransactionStatusChanged',
    'ExceptionCreated',
    'ExceptionAssigned',
    'ExceptionPriorityChanged',
    'ExceptionStatusChanged',
    'ExceptionNoteAdded',
    'ExceptionResolved',
    'PaymentRetrySucceeded',
    'PaymentRetryFailed',
    'SettlementImport',
    'ReconciliationCompleted',
    'ReconciliationResolved'
  ];
  readonly enumLabel = enumLabel;

  records: AuditLog[] = [];
  totalCount = 0;
  loading = false;
  error: string | null = null;

  search = '';
  entityType = '';
  action = '';
  from = '';
  to = '';
  page = 1;
  pageSize = 10;

  private readonly destroy$ = new Subject<void>();

  constructor(private readonly auditService: AuditService, private readonly dialog: MatDialog) {}

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.loading = true;
    this.error = null;
    this.auditService
      .search({
        page: this.page,
        pageSize: this.pageSize,
        search: this.search.trim() || undefined,
        entityType: this.entityType || undefined,
        action: this.action || undefined,
        from: this.from ? new Date(`${this.from}T00:00:00`).toISOString() : undefined,
        to: this.to ? new Date(`${this.to}T23:59:59.999`).toISOString() : undefined
      })
      .pipe(takeUntil(this.destroy$))
      .subscribe({
        next: (result) => {
          this.records = result.items;
          this.totalCount = result.totalCount;
          this.loading = false;
        },
        error: () => {
          this.loading = false;
          this.error = 'Could not load audit records.';
        }
      });
  }

  onSearch(search: string): void {
    this.search = search;
    this.page = 1;
    this.load();
  }

  onSelect(field: 'entityType' | 'action', event: Event): void {
    const value = (event.target as HTMLSelectElement).value;
    if (field === 'entityType') {
      this.entityType = value;
    } else {
      this.action = value;
    }
    this.page = 1;
    this.load();
  }

  onDate(field: 'from' | 'to', event: Event): void {
    const value = (event.target as HTMLInputElement).value;
    if (field === 'from') {
      this.from = value;
    } else {
      this.to = value;
    }
    this.page = 1;
    this.load();
  }

  clearFilters(): void {
    this.search = '';
    this.entityType = '';
    this.action = '';
    this.from = '';
    this.to = '';
    this.page = 1;
    this.load();
  }

  onPageChange(page: number): void {
    this.page = page;
    this.load();
  }

  onPageSizeChange(pageSize: number): void {
    this.pageSize = pageSize;
    this.page = 1;
    this.load();
  }

  view(record: AuditLog): void {
    this.dialog.open(AuditDetailDialogComponent, { data: { record }, width: '600px', autoFocus: false });
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }
}
