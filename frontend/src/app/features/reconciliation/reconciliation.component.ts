import { Component, OnDestroy, OnInit } from '@angular/core';
import { MatDialog } from '@angular/material/dialog';
import { Store } from '@ngrx/store';
import { Subject } from 'rxjs';
import { takeUntil } from 'rxjs/operators';
import { ReconciliationService } from '../../core/services/api-services';
import { NotificationService } from '../../core/services/notification.service';
import { AppState } from '../../store/app/app.state';
import { selectCanOperate } from '../../store/auth/auth.reducer';
import {
  ImportResult,
  RECONCILIATION_STATUSES,
  ReconciliationResult,
  ReconciliationStatus
} from '../../core/models/models';
import { enumLabel } from '../../core/utils/format';
import { ReconciliationDetailDialogComponent } from './reconciliation-detail-dialog.component';
import { ReconciliationResolveDialogComponent } from './reconciliation-resolve-dialog.component';

/** Settlement reconciliation: CSV import, matching results, discrepancy detail and manual resolution. */
@Component({
  selector: 'app-reconciliation',
  templateUrl: './reconciliation.component.html',
  styleUrls: ['./reconciliation.component.scss']
})
export class ReconciliationComponent implements OnInit, OnDestroy {
  readonly statuses = RECONCILIATION_STATUSES;
  readonly enumLabel = enumLabel;
  readonly canOperate$ = this.store.select(selectCanOperate);

  results: ReconciliationResult[] = [];
  totalCount = 0;
  loading = false;
  error: string | null = null;

  search = '';
  status: ReconciliationStatus | '' = '';
  resolution: '' | 'unresolved' | 'resolved' = '';
  page = 1;
  pageSize = 10;

  importing = false;
  lastImport: ImportResult | null = null;
  fileError: string | null = null;

  private readonly destroy$ = new Subject<void>();

  constructor(
    private readonly reconciliationService: ReconciliationService,
    private readonly notifications: NotificationService,
    private readonly dialog: MatDialog,
    private readonly store: Store<AppState>
  ) {}

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.loading = true;
    this.error = null;
    this.reconciliationService
      .getResults({
        page: this.page,
        pageSize: this.pageSize,
        search: this.search.trim() || undefined,
        status: this.status || undefined,
        isResolved: this.resolution === '' ? undefined : this.resolution === 'resolved'
      })
      .pipe(takeUntil(this.destroy$))
      .subscribe({
        next: (result) => {
          this.results = result.items;
          this.totalCount = result.totalCount;
          this.loading = false;
        },
        error: () => {
          this.loading = false;
          this.error = 'Could not load reconciliation results.';
        }
      });
  }

  onSearch(search: string): void {
    this.search = search;
    this.page = 1;
    this.load();
  }

  onStatusChange(event: Event): void {
    this.status = (event.target as HTMLSelectElement).value as ReconciliationStatus | '';
    this.page = 1;
    this.load();
  }

  onResolutionChange(event: Event): void {
    this.resolution = (event.target as HTMLSelectElement).value as '' | 'unresolved' | 'resolved';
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

  clearFilters(): void {
    this.search = '';
    this.status = '';
    this.resolution = '';
    this.page = 1;
    this.load();
  }

  triggerFileInput(fileInput: HTMLInputElement): void {
    fileInput.click();
  }

  onFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files && input.files[0];
    if (!file) {
      return;
    }

    this.fileError = null;
    if (!file.name.toLowerCase().endsWith('.csv')) {
      this.fileError = 'Only .csv files are accepted.';
      input.value = '';
      return;
    }
    if (file.size > 2 * 1024 * 1024) {
      this.fileError = 'The file is larger than the 2 MB limit.';
      input.value = '';
      return;
    }

    this.importing = true;
    this.reconciliationService
      .importCsv(file)
      .pipe(takeUntil(this.destroy$))
      .subscribe({
        next: (result) => {
          this.importing = false;
          this.lastImport = result;
          this.page = 1;
          this.notifications.success(
            `Imported ${result.totalSettlementRecords} settlement records from ${result.fileName}. ${result.matched} matched, ${result.totalDiscrepancies} discrepancies.`
          );
          this.load();
        },
        error: () => {
          this.importing = false;
        }
      });

    input.value = '';
  }

  downloadSample(): void {
    this.reconciliationService
      .downloadSampleFile()
      .pipe(takeUntil(this.destroy$))
      .subscribe({
        next: (blob) => {
          const url = URL.createObjectURL(blob);
          const anchor = document.createElement('a');
          anchor.href = url;
          anchor.download = 'bankops360-sample-settlement.csv';
          anchor.click();
          URL.revokeObjectURL(url);
          this.notifications.info('Sample settlement CSV downloaded. Upload it to run a reconciliation.');
        }
      });
  }

  viewDetail(result: ReconciliationResult): void {
    this.dialog.open(ReconciliationDetailDialogComponent, { data: { id: result.id }, width: '640px', autoFocus: false });
  }

  openResolve(result: ReconciliationResult): void {
    this.dialog
      .open(ReconciliationResolveDialogComponent, { data: { result }, width: '520px', autoFocus: false })
      .afterClosed()
      .pipe(takeUntil(this.destroy$))
      .subscribe((notes) => {
        if (typeof notes === 'string' && notes.trim().length >= 5) {
          this.reconciliationService.resolve(result.id, notes.trim()).subscribe({
            next: () => {
              this.notifications.success(`Discrepancy ${result.transactionReference} marked as resolved.`);
              this.load();
            }
          });
        }
      });
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }
}
