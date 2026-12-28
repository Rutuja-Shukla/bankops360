import { Action, createFeatureSelector, createReducer, createSelector, on } from '@ngrx/store';
import { AuditLog, DashboardSummary, ExceptionBreakdown, TransactionTrends } from '../../core/models/models';
import * as DashboardActions from './dashboard.actions';

export interface DashboardState {
  summary: DashboardSummary | null;
  summaryLoading: boolean;
  summaryError: string | null;
  trends: TransactionTrends | null;
  trendsLoading: boolean;
  trendsError: string | null;
  breakdown: ExceptionBreakdown | null;
  breakdownLoading: boolean;
  breakdownError: string | null;
  activities: AuditLog[];
  activitiesLoading: boolean;
  activitiesError: string | null;
}

export const initialDashboardState: DashboardState = {
  summary: null,
  summaryLoading: false,
  summaryError: null,
  trends: null,
  trendsLoading: false,
  trendsError: null,
  breakdown: null,
  breakdownLoading: false,
  breakdownError: null,
  activities: [],
  activitiesLoading: false,
  activitiesError: null
};

const baseReducer = createReducer(
  initialDashboardState,
  on(DashboardActions.loadSummary, (state) => ({ ...state, summaryLoading: true, summaryError: null })),
  on(DashboardActions.loadSummarySuccess, (state, { summary }) => ({ ...state, summary, summaryLoading: false })),
  on(DashboardActions.loadSummaryFailure, (state, { error }) => ({ ...state, summaryLoading: false, summaryError: error })),

  on(DashboardActions.loadTrends, (state) => ({ ...state, trendsLoading: true, trendsError: null })),
  on(DashboardActions.loadTrendsSuccess, (state, { trends }) => ({ ...state, trends, trendsLoading: false })),
  on(DashboardActions.loadTrendsFailure, (state, { error }) => ({ ...state, trendsLoading: false, trendsError: error })),

  on(DashboardActions.loadExceptionBreakdown, (state) => ({ ...state, breakdownLoading: true, breakdownError: null })),
  on(DashboardActions.loadExceptionBreakdownSuccess, (state, { breakdown }) => ({ ...state, breakdown, breakdownLoading: false })),
  on(DashboardActions.loadExceptionBreakdownFailure, (state, { error }) => ({ ...state, breakdownLoading: false, breakdownError: error })),

  on(DashboardActions.loadRecentActivities, (state) => ({ ...state, activitiesLoading: true, activitiesError: null })),
  on(DashboardActions.loadRecentActivitiesSuccess, (state, { activities }) => ({ ...state, activities, activitiesLoading: false })),
  on(DashboardActions.loadRecentActivitiesFailure, (state, { error }) => ({ ...state, activitiesLoading: false, activitiesError: error }))
);

export function dashboardReducer(state: DashboardState | undefined, action: Action): DashboardState {
  return baseReducer(state, action);
}

export const selectDashboardState = createFeatureSelector<DashboardState>('dashboard');
export const selectSummary = createSelector(selectDashboardState, (state) => state.summary);
export const selectSummaryLoading = createSelector(selectDashboardState, (state) => state.summaryLoading);
export const selectSummaryError = createSelector(selectDashboardState, (state) => state.summaryError);
export const selectTrends = createSelector(selectDashboardState, (state) => state.trends);
export const selectTrendsLoading = createSelector(selectDashboardState, (state) => state.trendsLoading);
export const selectBreakdown = createSelector(selectDashboardState, (state) => state.breakdown);
export const selectBreakdownLoading = createSelector(selectDashboardState, (state) => state.breakdownLoading);
export const selectActivities = createSelector(selectDashboardState, (state) => state.activities);
export const selectActivitiesLoading = createSelector(selectDashboardState, (state) => state.activitiesLoading);
