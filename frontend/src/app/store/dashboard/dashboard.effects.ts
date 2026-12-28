import { Injectable } from '@angular/core';
import { Actions, createEffect, ofType } from '@ngrx/effects';
import { of } from 'rxjs';
import { catchError, map, switchMap } from 'rxjs/operators';
import { DashboardService } from '../../core/services/api-services';
import { extractErrorMessage } from '../../core/utils/format';
import * as DashboardActions from './dashboard.actions';

@Injectable()
export class DashboardEffects {
  /** One action loads the whole dashboard by triggering the four independent requests. */
  loadDashboard$ = createEffect(() =>
    this.actions$.pipe(
      ofType(DashboardActions.loadDashboard),
      switchMap(() => [
        DashboardActions.loadSummary(),
        DashboardActions.loadTrends({ days: 14 }),
        DashboardActions.loadExceptionBreakdown(),
        DashboardActions.loadRecentActivities({ count: 8 })
      ])
    )
  );

  loadSummary$ = createEffect(() =>
    this.actions$.pipe(
      ofType(DashboardActions.loadSummary),
      switchMap(() =>
        this.dashboardService.getSummary().pipe(
          map((summary) => DashboardActions.loadSummarySuccess({ summary })),
          catchError((error) => of(DashboardActions.loadSummaryFailure({ error: extractErrorMessage(error) })))
        )
      )
    )
  );

  loadTrends$ = createEffect(() =>
    this.actions$.pipe(
      ofType(DashboardActions.loadTrends),
      switchMap(({ days }) =>
        this.dashboardService.getTrends(days).pipe(
          map((trends) => DashboardActions.loadTrendsSuccess({ trends })),
          catchError((error) => of(DashboardActions.loadTrendsFailure({ error: extractErrorMessage(error) })))
        )
      )
    )
  );

  loadExceptionBreakdown$ = createEffect(() =>
    this.actions$.pipe(
      ofType(DashboardActions.loadExceptionBreakdown),
      switchMap(() =>
        this.dashboardService.getExceptionBreakdown().pipe(
          map((breakdown) => DashboardActions.loadExceptionBreakdownSuccess({ breakdown })),
          catchError((error) => of(DashboardActions.loadExceptionBreakdownFailure({ error: extractErrorMessage(error) })))
        )
      )
    )
  );

  loadRecentActivities$ = createEffect(() =>
    this.actions$.pipe(
      ofType(DashboardActions.loadRecentActivities),
      switchMap(({ count }) =>
        this.dashboardService.getRecentActivities(count).pipe(
          map((activities) => DashboardActions.loadRecentActivitiesSuccess({ activities })),
          catchError((error) => of(DashboardActions.loadRecentActivitiesFailure({ error: extractErrorMessage(error) })))
        )
      )
    )
  );

  constructor(private readonly actions$: Actions, private readonly dashboardService: DashboardService) {}
}
