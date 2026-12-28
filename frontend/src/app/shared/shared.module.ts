import { NgModule } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule, ReactiveFormsModule } from '@angular/forms';
import { RouterModule } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatDialogModule } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatMenuModule } from '@angular/material/menu';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBarModule } from '@angular/material/snack-bar';
import { MatTooltipModule } from '@angular/material/tooltip';

import { PageHeaderComponent } from './components/page-header.component';
import { StatCardComponent } from './components/stat-card.component';
import { StatusBadgeComponent } from './components/status-badge.component';
import { SeverityBadgeComponent } from './components/severity-badge.component';
import { LoadingIndicatorComponent } from './components/loading-indicator.component';
import { EmptyStateComponent } from './components/empty-state.component';
import { PaginationComponent } from './components/pagination.component';
import { ConfirmDialogComponent } from './components/confirm-dialog.component';
import { SearchInputComponent } from './components/search-input.component';
import { TransactionTimelineComponent } from './components/transaction-timeline.component';
import { AuditTimelineComponent } from './components/audit-timeline.component';
import { LineChartComponent } from './components/charts/line-chart.component';
import { DonutChartComponent } from './components/charts/donut-chart.component';
import { MoneyPipe } from './pipes/money.pipe';

const MATERIAL_MODULES = [
  MatButtonModule,
  MatDialogModule,
  MatFormFieldModule,
  MatIconModule,
  MatInputModule,
  MatMenuModule,
  MatProgressSpinnerModule,
  MatSelectModule,
  MatSnackBarModule,
  MatTooltipModule
];

const SHARED_COMPONENTS = [
  PageHeaderComponent,
  StatCardComponent,
  StatusBadgeComponent,
  SeverityBadgeComponent,
  LoadingIndicatorComponent,
  EmptyStateComponent,
  PaginationComponent,
  ConfirmDialogComponent,
  SearchInputComponent,
  TransactionTimelineComponent,
  AuditTimelineComponent,
  LineChartComponent,
  DonutChartComponent,
  MoneyPipe
];

/** Reusable presentational components, pipes and the Angular Material modules used by feature modules. */
@NgModule({
  declarations: SHARED_COMPONENTS,
  imports: [CommonModule, RouterModule, FormsModule, ReactiveFormsModule, ...MATERIAL_MODULES],
  exports: [CommonModule, FormsModule, ReactiveFormsModule, RouterModule, ...MATERIAL_MODULES, ...SHARED_COMPONENTS]
})
export class SharedModule {}
