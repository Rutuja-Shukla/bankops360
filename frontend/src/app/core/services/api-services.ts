import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import {
  AuditLog,
  AuditQuery,
  DashboardSummary,
  ExceptionBreakdown,
  ExceptionDetail,
  ExceptionItem,
  ExceptionNote,
  ExceptionQuery,
  ImportResult,
  PagedResult,
  ReconciliationDetail,
  ReconciliationQuery,
  ReconciliationResult,
  RetryAttempt,
  RetryResult,
  Transaction,
  TransactionDetail,
  TransactionHistory,
  TransactionQuery,
  TransactionTrends,
  User,
  UserInfo
} from '../models/models';
import { buildParams } from './http-params.util';

const API = environment.apiUrl;

@Injectable({ providedIn: 'root' })
export class AuthService {
  constructor(private readonly http: HttpClient) {}

  csrf(): Observable<{ token: string }> {
    return this.http.get<{ token: string }>(`${API}/auth/csrf`);
  }

  login(email: string, password: string): Observable<UserInfo> {
    return this.http.post<UserInfo>(`${API}/auth/login`, { email, password });
  }

  logout(): Observable<void> {
    return this.http.post<void>(`${API}/auth/logout`, {});
  }

  me(): Observable<UserInfo> {
    return this.http.get<UserInfo>(`${API}/auth/me`);
  }
}

@Injectable({ providedIn: 'root' })
export class DashboardService {
  constructor(private readonly http: HttpClient) {}

  getSummary(): Observable<DashboardSummary> {
    return this.http.get<DashboardSummary>(`${API}/dashboard/summary`);
  }

  getTrends(days = 14): Observable<TransactionTrends> {
    return this.http.get<TransactionTrends>(`${API}/dashboard/transaction-trends`, { params: buildParams({ days }) });
  }

  getExceptionBreakdown(): Observable<ExceptionBreakdown> {
    return this.http.get<ExceptionBreakdown>(`${API}/dashboard/exception-breakdown`);
  }

  getRecentActivities(count = 8): Observable<AuditLog[]> {
    return this.http.get<AuditLog[]>(`${API}/dashboard/recent-activities`, { params: buildParams({ count }) });
  }
}

@Injectable({ providedIn: 'root' })
export class TransactionService {
  constructor(private readonly http: HttpClient) {}

  getTransactions(query: TransactionQuery): Observable<PagedResult<Transaction>> {
    return this.http.get<PagedResult<Transaction>>(`${API}/transactions`, { params: buildParams({ ...query }) });
  }

  getById(id: string): Observable<TransactionDetail> {
    return this.http.get<TransactionDetail>(`${API}/transactions/${id}`);
  }

  getHistory(id: string): Observable<TransactionHistory[]> {
    return this.http.get<TransactionHistory[]>(`${API}/transactions/${id}/history`);
  }

  retry(id: string, idempotencyKey: string): Observable<RetryResult> {
    return this.http.post<RetryResult>(`${API}/transactions/${id}/retry`, {}, { headers: { 'Idempotency-Key': idempotencyKey } });
  }

  getRetries(query: { page: number; pageSize: number; status?: string; search?: string }): Observable<PagedResult<RetryAttempt>> {
    return this.http.get<PagedResult<RetryAttempt>>(`${API}/payment-retries`, { params: buildParams({ ...query }) });
  }
}

@Injectable({ providedIn: 'root' })
export class ExceptionService {
  constructor(private readonly http: HttpClient) {}

  getExceptions(query: ExceptionQuery): Observable<PagedResult<ExceptionItem>> {
    return this.http.get<PagedResult<ExceptionItem>>(`${API}/exceptions`, { params: buildParams({ ...query }) });
  }

  getById(id: string): Observable<ExceptionDetail> {
    return this.http.get<ExceptionDetail>(`${API}/exceptions/${id}`);
  }

  create(request: { transactionId: string; category: string; severity: string; description: string; rootCause?: string }): Observable<ExceptionItem> {
    return this.http.post<ExceptionItem>(`${API}/exceptions`, request);
  }

  assign(id: string, analystId: string): Observable<ExceptionItem> {
    return this.http.put<ExceptionItem>(`${API}/exceptions/${id}/assign`, { analystId });
  }

  updateStatus(id: string, status: string, note?: string): Observable<ExceptionItem> {
    return this.http.put<ExceptionItem>(`${API}/exceptions/${id}/status`, { status, note });
  }

  updateSeverity(id: string, severity: string): Observable<ExceptionItem> {
    return this.http.put<ExceptionItem>(`${API}/exceptions/${id}/severity`, { severity });
  }

  addNote(id: string, note: string): Observable<ExceptionNote> {
    return this.http.post<ExceptionNote>(`${API}/exceptions/${id}/notes`, { note });
  }

  resolve(id: string, resolutionReason: string, resolutionNotes: string): Observable<ExceptionItem> {
    return this.http.post<ExceptionItem>(`${API}/exceptions/${id}/resolve`, { resolutionReason, resolutionNotes });
  }
}

@Injectable({ providedIn: 'root' })
export class ReconciliationService {
  constructor(private readonly http: HttpClient) {}

  getResults(query: ReconciliationQuery): Observable<PagedResult<ReconciliationResult>> {
    return this.http.get<PagedResult<ReconciliationResult>>(`${API}/reconciliation`, { params: buildParams({ ...query }) });
  }

  getById(id: string): Observable<ReconciliationDetail> {
    return this.http.get<ReconciliationDetail>(`${API}/reconciliation/${id}`);
  }

  resolve(id: string, resolutionNotes: string): Observable<ReconciliationResult> {
    return this.http.post<ReconciliationResult>(`${API}/reconciliation/${id}/resolve`, { resolutionNotes });
  }

  importCsv(file: File): Observable<ImportResult> {
    const form = new FormData();
    form.append('file', file, file.name);
    return this.http.post<ImportResult>(`${API}/reconciliation/import`, form);
  }

  downloadSampleFile(): Observable<Blob> {
    return this.http.get(`${API}/reconciliation/sample-file`, { responseType: 'blob' });
  }
}

@Injectable({ providedIn: 'root' })
export class AuditService {
  constructor(private readonly http: HttpClient) {}

  search(query: AuditQuery): Observable<PagedResult<AuditLog>> {
    return this.http.get<PagedResult<AuditLog>>(`${API}/audit`, { params: buildParams({ ...query }) });
  }
}

@Injectable({ providedIn: 'root' })
export class UserService {
  constructor(private readonly http: HttpClient) {}

  getUsers(): Observable<User[]> {
    return this.http.get<User[]>(`${API}/users`);
  }

  getAnalysts(): Observable<User[]> {
    return this.http.get<User[]>(`${API}/users/analysts`);
  }

  createUser(request: { email: string; fullName: string; password: string; role: string }): Observable<User> {
    return this.http.post<User>(`${API}/users`, request);
  }

  changeRole(userId: string, role: string): Observable<User> {
    return this.http.put<User>(`${API}/users/${userId}/role`, { role });
  }
}
