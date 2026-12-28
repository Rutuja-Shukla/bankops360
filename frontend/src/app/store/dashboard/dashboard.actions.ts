import { createAction, props } from '@ngrx/store';
import { AuditLog, DashboardSummary, ExceptionBreakdown, TransactionTrends } from '../../core/models/models';

export const loadDashboard = createAction('[Dashboard] Load dashboard');
export const loadSummary = createAction('[Dashboard] Load summary');
export const loadSummarySuccess = createAction('[Dashboard] Load summary success', props<{ summary: DashboardSummary }>());
export const loadSummaryFailure = createAction('[Dashboard] Load summary failure', props<{ error: string }>());

export const loadTrends = createAction('[Dashboard] Load trends', props<{ days: number }>());
export const loadTrendsSuccess = createAction('[Dashboard] Load trends success', props<{ trends: TransactionTrends }>());
export const loadTrendsFailure = createAction('[Dashboard] Load trends failure', props<{ error: string }>());

export const loadExceptionBreakdown = createAction('[Dashboard] Load exception breakdown');
export const loadExceptionBreakdownSuccess = createAction(
  '[Dashboard] Load exception breakdown success',
  props<{ breakdown: ExceptionBreakdown }>()
);
export const loadExceptionBreakdownFailure = createAction('[Dashboard] Load exception breakdown failure', props<{ error: string }>());

export const loadRecentActivities = createAction('[Dashboard] Load recent activities', props<{ count: number }>());
export const loadRecentActivitiesSuccess = createAction('[Dashboard] Load recent activities success', props<{ activities: AuditLog[] }>());
export const loadRecentActivitiesFailure = createAction('[Dashboard] Load recent activities failure', props<{ error: string }>());
