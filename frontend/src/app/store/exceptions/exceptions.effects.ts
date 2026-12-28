import { Injectable } from '@angular/core';
import { Router } from '@angular/router';
import { Actions, createEffect, ofType } from '@ngrx/effects';
import { Store } from '@ngrx/store';
import { of } from 'rxjs';
import { catchError, map, switchMap, tap, withLatestFrom } from 'rxjs/operators';
import { ExceptionService } from '../../core/services/api-services';
import { NotificationService } from '../../core/services/notification.service';
import { extractErrorMessage } from '../../core/utils/format';
import { AppState } from '../app/app.state';
import * as ExceptionsActions from './exceptions.actions';
import { selectExceptionQuery } from './exceptions.reducer';

@Injectable()
export class ExceptionsEffects {
  queryChanged$ = createEffect(() =>
    this.actions$.pipe(
      ofType(ExceptionsActions.setExceptionQuery),
      map(() => ExceptionsActions.loadExceptions())
    )
  );

  loadExceptions$ = createEffect(() =>
    this.actions$.pipe(
      ofType(ExceptionsActions.loadExceptions),
      withLatestFrom(this.store.select(selectExceptionQuery)),
      switchMap(([, query]) =>
        this.exceptionService.getExceptions(query).pipe(
          map((result) => ExceptionsActions.loadExceptionsSuccess({ result })),
          catchError((error) => of(ExceptionsActions.loadExceptionsFailure({ error: extractErrorMessage(error) })))
        )
      )
    )
  );

  loadException$ = createEffect(() =>
    this.actions$.pipe(
      ofType(ExceptionsActions.loadException),
      switchMap(({ id }) =>
        this.exceptionService.getById(id).pipe(
          map((detail) => ExceptionsActions.loadExceptionSuccess({ detail })),
          catchError((error) => of(ExceptionsActions.loadExceptionFailure({ error: extractErrorMessage(error) })))
        )
      )
    )
  );

  createException$ = createEffect(() =>
    this.actions$.pipe(
      ofType(ExceptionsActions.createException),
      switchMap(({ request }) =>
        this.exceptionService.create(request).pipe(
          map((created) =>
            ExceptionsActions.exceptionMutationSuccess({
              id: created.id,
              created: true,
              message: `Exception ${created.exceptionCode} created.`
            })
          ),
          catchError((error) => of(ExceptionsActions.exceptionMutationFailure({ error: extractErrorMessage(error) })))
        )
      )
    )
  );

  assignException$ = createEffect(() =>
    this.actions$.pipe(
      ofType(ExceptionsActions.assignException),
      switchMap(({ id, analystId }) =>
        this.exceptionService.assign(id, analystId).pipe(
          map(() => ExceptionsActions.exceptionMutationSuccess({ id, message: 'Exception assigned.' })),
          catchError((error) => of(ExceptionsActions.exceptionMutationFailure({ error: extractErrorMessage(error) })))
        )
      )
    )
  );

  updateStatus$ = createEffect(() =>
    this.actions$.pipe(
      ofType(ExceptionsActions.updateExceptionStatus),
      switchMap(({ id, status, note }) =>
        this.exceptionService.updateStatus(id, status, note).pipe(
          map(() => ExceptionsActions.exceptionMutationSuccess({ id, message: 'Exception status updated.' })),
          catchError((error) => of(ExceptionsActions.exceptionMutationFailure({ error: extractErrorMessage(error) })))
        )
      )
    )
  );

  updateSeverity$ = createEffect(() =>
    this.actions$.pipe(
      ofType(ExceptionsActions.updateExceptionSeverity),
      switchMap(({ id, severity }) =>
        this.exceptionService.updateSeverity(id, severity).pipe(
          map(() => ExceptionsActions.exceptionMutationSuccess({ id, message: 'Exception priority updated.' })),
          catchError((error) => of(ExceptionsActions.exceptionMutationFailure({ error: extractErrorMessage(error) })))
        )
      )
    )
  );

  addNote$ = createEffect(() =>
    this.actions$.pipe(
      ofType(ExceptionsActions.addExceptionNote),
      switchMap(({ id, note }) =>
        this.exceptionService.addNote(id, note).pipe(
          map(() => ExceptionsActions.exceptionMutationSuccess({ id, message: 'Investigation note added.' })),
          catchError((error) => of(ExceptionsActions.exceptionMutationFailure({ error: extractErrorMessage(error) })))
        )
      )
    )
  );

  resolveException$ = createEffect(() =>
    this.actions$.pipe(
      ofType(ExceptionsActions.resolveException),
      switchMap(({ id, resolutionReason, resolutionNotes }) =>
        this.exceptionService.resolve(id, resolutionReason, resolutionNotes).pipe(
          map(() => ExceptionsActions.exceptionMutationSuccess({ id, message: 'Exception resolved.' })),
          catchError((error) => of(ExceptionsActions.exceptionMutationFailure({ error: extractErrorMessage(error) })))
        )
      )
    )
  );

  /** After any successful mutation show a message and refresh the detail and the list. */
  mutationSuccess$ = createEffect(() =>
    this.actions$.pipe(
      ofType(ExceptionsActions.exceptionMutationSuccess),
      tap(({ message, created, id }) => {
        this.notifications.success(message);
        if (created) {
          this.router.navigate(['/exceptions', id]);
        }
      }),
      switchMap(({ id }) => [ExceptionsActions.loadException({ id }), ExceptionsActions.loadExceptions()])
    )
  );

  mutationFailure$ = createEffect(
    () =>
      this.actions$.pipe(
        ofType(ExceptionsActions.exceptionMutationFailure),
        tap(({ error }) => this.notifications.error(error))
      ),
    { dispatch: false }
  );

  constructor(
    private readonly actions$: Actions,
    private readonly store: Store<AppState>,
    private readonly exceptionService: ExceptionService,
    private readonly notifications: NotificationService,
    private readonly router: Router
  ) {}
}
