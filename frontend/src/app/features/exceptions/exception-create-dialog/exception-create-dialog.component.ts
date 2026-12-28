import { Component, OnDestroy, OnInit } from '@angular/core';
import { FormBuilder, FormGroup, Validators } from '@angular/forms';
import { MatDialogRef } from '@angular/material/dialog';
import { Store } from '@ngrx/store';
import { Subject } from 'rxjs';
import { takeUntil } from 'rxjs/operators';
import { AppState } from '../../../store/app/app.state';
import { TransactionService } from '../../../core/services/api-services';
import {
  EXCEPTION_CATEGORIES,
  EXCEPTION_SEVERITIES,
  ExceptionCategory,
  ExceptionSeverity,
  Transaction
} from '../../../core/models/models';
import { enumLabel } from '../../../core/utils/format';
import { noWhitespaceValidator, trimmedMinLength } from '../../../shared/validators/form-validators';
import { createException } from '../../../store/exceptions/exceptions.actions';

/** Dialog that opens a new exception for an existing (normally failed) transaction. */
@Component({
  selector: 'app-exception-create-dialog',
  template: `
    <h2 mat-dialog-title>Open payment exception</h2>
    <mat-dialog-content>
      <form [formGroup]="form" class="dialog-form" novalidate>
        <label class="field">
          <span>Search failed payments</span>
          <div class="search-row">
            <input type="text" [value]="search" (input)="onSearchInput($event)" (keyup.enter)="findTransactions()" placeholder="Reference or transaction ID" aria-label="Search failed payments" />
            <button type="button" class="btn btn--sm" (click)="findTransactions()">Find</button>
          </div>
        </label>

        <label class="field">
          <span>Related transaction</span>
          <select formControlName="transactionId" aria-label="Related transaction">
            <option value="">Select a failed payment…</option>
            <option *ngFor="let tx of transactions" [value]="tx.id">
              {{ tx.referenceNumber }} · {{ tx.amount | money: tx.currency }} · {{ enumLabel(tx.paymentType) }}
            </option>
          </select>
        </label>
        <p class="hint" *ngIf="!loadingTransactions && transactions.length === 0">No failed payments are available for a new exception.</p>
        <p class="hint" *ngIf="transactions.length > 0">Only failed payments without an open exception can receive a new exception.</p>

        <div class="two-col">
          <label class="field">
            <span>Category</span>
            <select formControlName="category" aria-label="Exception category">
              <option *ngFor="let category of categories" [value]="category">{{ enumLabel(category) }}</option>
            </select>
          </label>
          <label class="field">
            <span>Severity</span>
            <select formControlName="severity" aria-label="Exception severity">
              <option *ngFor="let severity of severities" [value]="severity">{{ enumLabel(severity) }}</option>
            </select>
          </label>
        </div>

        <label class="field">
          <span>Description</span>
          <textarea formControlName="description" rows="3" placeholder="What happened? (at least 5 characters)" aria-label="Description"></textarea>
          <small class="error" *ngIf="form.get('description')?.invalid && form.get('description')?.touched">Enter a description of at least 5 characters.</small>
        </label>

        <label class="field">
          <span>Root cause (optional)</span>
          <input type="text" formControlName="rootCause" placeholder="For example: beneficiary validation failure" aria-label="Root cause" />
        </label>

        <p class="error" *ngIf="form.get('transactionId')?.touched && form.get('transactionId')?.invalid">Select the related transaction.</p>
      </form>
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button type="button" class="btn btn--ghost" (click)="dialogRef.close()">Cancel</button>
      <button type="button" class="btn btn--primary" [disabled]="form.invalid" (click)="submit()">Create exception</button>
    </mat-dialog-actions>
  `,
  styles: [
    `
      .dialog-form {
        display: flex;
        flex-direction: column;
        gap: 12px;
        min-width: min(520px, 78vw);
        padding-top: 4px;
      }
      .field {
        min-width: 0;
      }
      .search-row {
        display: flex;
        gap: 8px;

        input {
          flex: 1;
        }
      }
      textarea {
        border: 1px solid var(--border);
        border-radius: 8px;
        padding: 8px 10px;
        font: inherit;
        font-size: 0.88rem;
        resize: vertical;
      }
      .two-col {
        display: grid;
        grid-template-columns: 1fr 1fr;
        gap: 12px;
      }
      .hint {
        margin: -6px 0 0;
        font-size: 0.74rem;
        color: var(--muted);
      }
      .error {
        color: var(--danger);
        font-size: 0.76rem;
        margin: -6px 0 0;
      }
    `
  ]
})
export class ExceptionCreateDialogComponent implements OnInit, OnDestroy {
  readonly categories = EXCEPTION_CATEGORIES;
  readonly severities = EXCEPTION_SEVERITIES;
  readonly enumLabel = enumLabel;

  readonly form: FormGroup;
  transactions: Transaction[] = [];
  search = '';
  loadingTransactions = false;

  private readonly destroy$ = new Subject<void>();

  constructor(
    public readonly dialogRef: MatDialogRef<ExceptionCreateDialogComponent>,
    private readonly fb: FormBuilder,
    private readonly store: Store<AppState>,
    private readonly transactionService: TransactionService
  ) {
    this.form = this.fb.nonNullable.group({
      transactionId: ['', Validators.required],
      category: [EXCEPTION_CATEGORIES[0] as ExceptionCategory, Validators.required],
      severity: ['Medium' as ExceptionSeverity, Validators.required],
      description: ['', [Validators.required, noWhitespaceValidator, trimmedMinLength(5)]],
      rootCause: ['']
    });
  }

  ngOnInit(): void {
    this.findTransactions();
  }

  onSearchInput(event: Event): void {
    this.search = (event.target as HTMLInputElement).value;
  }

  findTransactions(): void {
    this.loadingTransactions = true;
    this.transactionService
      .getTransactions({ page: 1, pageSize: 25, status: 'Failed', search: this.search.trim(), sortBy: 'transactionDate', sortOrder: 'desc' })
      .pipe(takeUntil(this.destroy$))
      .subscribe({
        next: (result) => {
          this.transactions = result.items.filter((tx) => tx.openExceptionCount === 0);
          this.loadingTransactions = false;
        },
        error: () => {
          this.transactions = [];
          this.loadingTransactions = false;
        }
      });
  }

  submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    const value = this.form.getRawValue() as { transactionId: string; category: ExceptionCategory; severity: ExceptionSeverity; description: string; rootCause: string };
    this.store.dispatch(
      createException({
        request: {
          transactionId: value.transactionId,
          category: value.category,
          severity: value.severity,
          description: value.description.trim(),
          rootCause: value.rootCause.trim() || undefined
        }
      })
    );
    this.dialogRef.close();
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }
}
