import { Injectable } from '@angular/core';
import { Actions, createEffect, ofType } from '@ngrx/effects';
import { Store } from '@ngrx/store';
import { of } from 'rxjs';
import { catchError, map, switchMap, tap, withLatestFrom } from 'rxjs/operators';
import { TransactionService } from '../../core/services/api-services';
import { NotificationService } from '../../core/services/notification.service';
import { extractErrorMessage } from '../../core/utils/format';
import { AppState } from '../app/app.state';
import * as TransactionsActions from './transactions.actions';
import { selectTransactionQuery } from './transactions.reducer';

@Injectable()
export class TransactionsEffects {
  /** Any query change (filters, sorting, paging) reloads the list from the server. */
  queryChanged$ = createEffect(() =>
    this.actions$.pipe(
      ofType(TransactionsActions.setTransactionQuery),
      map(() => TransactionsActions.loadTransactions())
    )
  );

  loadTransactions$ = createEffect(() =>
    this.actions$.pipe(
      ofType(TransactionsActions.loadTransactions),
      withLatestFrom(this.store.select(selectTransactionQuery)),
      switchMap(([, query]) =>
        this.transactionService.getTransactions(query).pipe(
          map((result) => TransactionsActions.loadTransactionsSuccess({ result })),
          catchError((error) => of(TransactionsActions.loadTransactionsFailure({ error: extractErrorMessage(error) })))
        )
      )
    )
  );

  loadTransaction$ = createEffect(() =>
    this.actions$.pipe(
      ofType(TransactionsActions.loadTransaction),
      switchMap(({ id }) =>
        this.transactionService.getById(id).pipe(
          map((detail) => TransactionsActions.loadTransactionSuccess({ detail })),
          catchError((error) => of(TransactionsActions.loadTransactionFailure({ error: extractErrorMessage(error) })))
        )
      )
    )
  );

  /** Calls the simulated retry endpoint. The Idempotency-Key makes repeated calls safe. */
  retryTransaction$ = createEffect(() =>
    this.actions$.pipe(
      ofType(TransactionsActions.retryTransaction),
      switchMap(({ id, idempotencyKey }) =>
        this.transactionService.retry(id, idempotencyKey).pipe(
          map((result) => TransactionsActions.retryTransactionSuccess({ result })),
          catchError((error) => of(TransactionsActions.retryTransactionFailure({ error: extractErrorMessage(error) })))
        )
      )
    )
  );

  /** After a retry, show the outcome and reload the detail and list from the API. */
  retrySuccess$ = createEffect(() =>
    this.actions$.pipe(
      ofType(TransactionsActions.retryTransactionSuccess),
      tap(({ result }) => {
        if (result.succeeded) {
          this.notifications.success(`Simulated retry succeeded. Payment ${result.transactionReference} is now Completed.`);
        } else {
          this.notifications.info(result.idempotentReplay ? result.message : `Simulated retry failed: ${result.attempt.outcomeMessage}`);
        }
      }),
      switchMap(({ result }) => [
        TransactionsActions.loadTransaction({ id: result.transactionId }),
        TransactionsActions.loadTransactions()
      ])
    )
  );

  retryFailure$ = createEffect(
    () =>
      this.actions$.pipe(
        ofType(TransactionsActions.retryTransactionFailure),
        tap(({ error }) => this.notifications.error(error))
      ),
    { dispatch: false }
  );

  constructor(
    private readonly actions$: Actions,
    private readonly store: Store<AppState>,
    private readonly transactionService: TransactionService,
    private readonly notifications: NotificationService
  ) {}
}
