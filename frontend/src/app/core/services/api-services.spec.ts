import { TestBed } from '@angular/core/testing';
import { HttpClientTestingModule, HttpTestingController } from '@angular/common/http/testing';
import { AuthService, ExceptionService, ReconciliationService, TransactionService, UserService } from './api-services';
import { environment } from '../../../environments/environment';

describe('API services', () => {
  let http: HttpTestingController;
  let transactions: TransactionService;
  let auth: AuthService;
  let exceptions: ExceptionService;
  let reconciliation: ReconciliationService;
  let users: UserService;

  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [HttpClientTestingModule] });
    http = TestBed.inject(HttpTestingController);
    transactions = TestBed.inject(TransactionService);
    auth = TestBed.inject(AuthService);
    exceptions = TestBed.inject(ExceptionService);
    reconciliation = TestBed.inject(ReconciliationService);
    users = TestBed.inject(UserService);
  });

  afterEach(() => http.verify());

  it('sends transaction query parameters, skipping empty values', () => {
    transactions.getTransactions({ page: 2, pageSize: 20, status: 'Failed', search: 'PAY-1', currency: '', sortBy: 'amount', sortOrder: 'desc' }).subscribe();

    const req = http.expectOne((r) => r.url === `${environment.apiUrl}/transactions`);
    expect(req.request.method).toBe('GET');
    expect(req.request.params.get('page')).toBe('2');
    expect(req.request.params.get('pageSize')).toBe('20');
    expect(req.request.params.get('status')).toBe('Failed');
    expect(req.request.params.get('search')).toBe('PAY-1');
    expect(req.request.params.has('currency')).toBeFalse();
    expect(req.request.params.get('sortBy')).toBe('amount');
    req.flush({ items: [], page: 2, pageSize: 20, totalCount: 0, totalPages: 0 });
  });

  it('sends the Idempotency-Key header when retrying a transaction', () => {
    transactions.retry('tx-1', 'key-123').subscribe();
    const req = http.expectOne(`${environment.apiUrl}/transactions/tx-1/retry`);
    expect(req.request.method).toBe('POST');
    expect(req.request.headers.get('Idempotency-Key')).toBe('key-123');
    req.flush({});
  });

  it('handles authentication calls', () => {
    auth.login('analyst@bankops360.demo', 'Analyst#2026').subscribe();
    const loginReq = http.expectOne(`${environment.apiUrl}/auth/login`);
    expect(loginReq.request.body).toEqual({ email: 'analyst@bankops360.demo', password: 'Analyst#2026' });
    loginReq.flush({ id: '1', email: 'analyst@bankops360.demo', fullName: 'Priya Sharma', roles: ['OperationsAnalyst'] });

    auth.me().subscribe();
    http.expectOne(`${environment.apiUrl}/auth/me`).flush({});

    auth.csrf().subscribe();
    http.expectOne(`${environment.apiUrl}/auth/csrf`).flush({ token: 'x' });

    auth.logout().subscribe();
    http.expectOne(`${environment.apiUrl}/auth/logout`).flush(null);
  });

  it('calls exception workflow endpoints', () => {
    exceptions.updateStatus('e1', 'Investigating', 'Checking logs').subscribe();
    const status = http.expectOne(`${environment.apiUrl}/exceptions/e1/status`);
    expect(status.request.method).toBe('PUT');
    expect(status.request.body).toEqual({ status: 'Investigating', note: 'Checking logs' });
    status.flush({});

    exceptions.resolve('e1', 'Fixed', 'Resolved manually').subscribe();
    const resolve = http.expectOne(`${environment.apiUrl}/exceptions/e1/resolve`);
    expect(resolve.request.body).toEqual({ resolutionReason: 'Fixed', resolutionNotes: 'Resolved manually' });
    resolve.flush({});
  });

  it('uploads reconciliation CSV as multipart form data', () => {
    const file = new File(['a,b'], 'settlement.csv', { type: 'text/csv' });
    reconciliation.importCsv(file).subscribe();

    const req = http.expectOne(`${environment.apiUrl}/reconciliation/import`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body instanceof FormData).toBeTrue();
    expect((req.request.body as FormData).get('file')).toBeTruthy();
    req.flush({});
  });

  it('requests the user list and analyst list', () => {
    let userCount = -1;
    users.getUsers().subscribe((list) => (userCount = list.length));
    const allReq = http.expectOne(`${environment.apiUrl}/users`);
    expect(allReq.request.method).toBe('GET');
    allReq.flush([]);
    expect(userCount).toBe(0);

    users.getAnalysts().subscribe();
    const analystsReq = http.expectOne(`${environment.apiUrl}/users/analysts`);
    expect(analystsReq.request.method).toBe('GET');
    analystsReq.flush([]);
  });
});
