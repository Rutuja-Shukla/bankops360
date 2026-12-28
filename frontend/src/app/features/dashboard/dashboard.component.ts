import { Component, OnDestroy, OnInit } from '@angular/core';
import { Store } from '@ngrx/store';
import { Subject } from 'rxjs';
import { takeUntil } from 'rxjs/operators';
import { AppState } from '../../store/app/app.state';
import { loadDashboard } from '../../store/dashboard/dashboard.actions';
import {
  selectActivities,
  selectActivitiesLoading,
  selectBreakdown,
  selectBreakdownLoading,
  selectSummary,
  selectSummaryError,
  selectSummaryLoading,
  selectTrends,
  selectTrendsLoading
} from '../../store/dashboard/dashboard.reducer';
import { enumLabel } from '../../core/utils/format';
import { ExceptionCategory, PaymentStatus } from '../../core/models/models';
import { DonutSegment } from '../../shared/components/charts/donut-chart.component';
import { LineChartPoint } from '../../shared/components/charts/line-chart.component';

const STATUS_COLORS: Record<string, string> = {
  Completed: '#067647',
  Failed: '#b42318',
  Pending: '#175cd3',
  UnderReview: '#b54708',
  Reversed: '#667085'
};

/** Executive dashboard. Every number comes from the API (GET /api/v1/dashboard/*). */
@Component({
  selector: 'app-dashboard',
  templateUrl: './dashboard.component.html',
  styleUrls: ['./dashboard.component.scss']
})
export class DashboardComponent implements OnInit, OnDestroy {
  readonly summary$ = this.store.select(selectSummary);
  readonly summaryLoading$ = this.store.select(selectSummaryLoading);
  readonly summaryError$ = this.store.select(selectSummaryError);
  readonly trends$ = this.store.select(selectTrends);
  readonly trendsLoading$ = this.store.select(selectTrendsLoading);
  readonly breakdown$ = this.store.select(selectBreakdown);
  readonly breakdownLoading$ = this.store.select(selectBreakdownLoading);
  readonly activities$ = this.store.select(selectActivities);
  readonly activitiesLoading$ = this.store.select(selectActivitiesLoading);

  readonly enumLabel = enumLabel;
  private readonly destroy$ = new Subject<void>();

  volumePoints: LineChartPoint[] = [];
  valuePoints: LineChartPoint[] = [];
  donutSegments: DonutSegment[] = [];
  maxCategoryTotal = 1;
  today = new Date();

  constructor(private readonly store: Store<AppState>) {}

  ngOnInit(): void {
    this.store.dispatch(loadDashboard());

    this.trends$.pipe(takeUntil(this.destroy$)).subscribe((trends) => {
      if (!trends) {
        return;
      }
      this.volumePoints = trends.daily.map((point) => ({ label: this.shortDate(point.date), value: point.transactionCount }));
      this.valuePoints = trends.daily.map((point) => ({ label: this.shortDate(point.date), value: Math.round(point.totalValue) }));
      this.donutSegments = trends.statusDistribution.map((status) => ({
        label: enumLabel(status.label),
        value: status.count,
        color: STATUS_COLORS[status.label] ?? '#98a2b3'
      }));
    });

    this.breakdown$.pipe(takeUntil(this.destroy$)).subscribe((breakdown) => {
      if (!breakdown) {
        return;
      }
      this.maxCategoryTotal = Math.max(1, ...breakdown.byCategory.map((category) => category.total));
    });
  }

  refresh(): void {
    this.store.dispatch(loadDashboard());
  }

  shortDate(value: string): string {
    const date = new Date(value);
    return date.toLocaleDateString('en-GB', { day: '2-digit', month: 'short', timeZone: 'UTC' });
  }

  barWidth(total: number): number {
    return Math.round((total / this.maxCategoryTotal) * 100);
  }

  categoryLabel(category: ExceptionCategory): string {
    return enumLabel(category);
  }

  paymentStatusLabel(status: PaymentStatus): string {
    return enumLabel(status);
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }
}
