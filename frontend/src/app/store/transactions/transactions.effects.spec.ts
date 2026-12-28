import { TestBed } from '@angular/core/testing';
import { HttpClientTestingModule, HttpTestingController } from '@angular/common/http/testing';
import { provideMockActions } from '@ngrx/effects/testing';
import { provideMockStore, MockStore } from '@ngrx/store/testing';
import { Action } from '@ngrx/store';
import { Observable, of, Subject } from 'rxjs';
import { take } from 'rxjs/operators';
import { TransactionsEffects } from './transactions.effects';
import { ExceptionsEffects } from '../exceptions/exceptions.effects';
import * as TransactionsActions from './transactions.actions';
import * as ExceptionsActions from '../exceptions/exceptions.actions';
import { TransactionService, ExceptionService } from '../../core/services/api-services';
import { NotificationService } from '../../core/services/notification.service';
import { Router } from '@angular/router';
import { environment } from '../../../environments/environment';
import { defaultTransactionQuery, initialTransactionsState } from './transactions.reducer';
import { defaultExceptionQuery, initialExceptionsState } from '../exceptions/exceptions.reducer';
import { TransactionDetail, Transaction, PagedResult, RetryResult, ExceptionItem } from '../../core/models/models';

const tx = { id: 't1', referenceNumber: 'PAY-TEST-0001', status: 'Failed' } as Transaction;

describe('TransactionsEffects', () => {
  let actions$: Subject<Action>;
  let effects: TransactionsEffects;
  let http: HttpTestingController;
  let store: MockStore;
  let notifications: jasmine.SpyObj<NotificationService>;

  beforeEach(() => {
    actions$ = new Subject<Action>();
    notifications = jasmine.createSpyObj<NotificationService>('NotificationService', ['success', 'error', 'info']);

    TestBed.configureTestingModule({
      imports: [HttpClientTestingModule],
      providers: [
        TransactionsEffects,
        TransactionService,
        provideMockActions(() => actions$),
        provideMockStore({
          initialState: { transactions: { ...initialTransactionsState, query: { ...defaultTransactionQuery, status: 'Failed' } } }
        }),
        { provide: NotificationService, useValue: notifications }
      ]
    });

    effects = TestBed.inject(TransactionsEffects);
    http = TestBed.inject(HttpTestingController);
    store = TestBed.inject(MockStore);
  });

  afterEach(() => http.verify());

  it('loads transactions with the current query and maps a success action', (done) => {
    effects.loadTransactions$.subscribe((action) => {
      expect(action).toEqual(TransactionsActions.loadTransactionsSuccess({ result: { items: [tx], page: 1, pageSize: 10, totalCount: 1, totalPages: 1 } }));
      done();
    });

    actions$.next(TransactionsActions.loadTransactions());
    const req = http.expectOne((r) => r.url === `${environment.apiUrl}/transactions`);
    expect(req.request.method).toBe('GET');
    expect(req.request.params.get('status')).toBe('Failed');
    expect(req.request.params.get('page')).toBe('1');
    req.flush({ items: [tx], page: 1, pageSize: 10, totalCount: 1, totalPages: 1 });
  });

  it('maps an API error to loadTransactionsFailure', (done) => {
    effects.loadTransactions$.subscribe((action) => {
      expect(action.type).toBe(TransactionsActions.loadTransactionsFailure.type);
      done();
    });

    actions$.next(TransactionsActions.loadTransactions());
    const req = http.expectOne((r) => r.url === `${environment.apiUrl}/transactions`);
    req.flush({ detail: 'Server error' }, { status: 500, statusText: 'Server Error' });
  });

  it('maps query changes to a list reload', (done) => {
    effects.queryChanged$.subscribe((action) => {
      expect(action).toEqual(TransactionsActions.loadTransactions());
      done();
    });
    actions$.next(TransactionsActions.setTransactionQuery({ changes: { status: 'Completed' } }));
  });

  it('posts a retry with the Idempotency-Key header and maps the result', (done) => {
    const result: RetryResult = {
      transactionId: 't1',
      transactionReference: 'PAY-TEST-0001',
      attempt: { id: 'a1', transactionId: 't1', transactionReference: 'PAY-TEST-0001', attemptNumber: 1, status: 'Succeeded', outcomeMessage: 'ok', isSimulated: true, requestedBy: 'Priya', requestedAtUtc: '', completedAtUtc: '' },
      transactionStatus: 'Completed',
      succeeded: true,
      idempotentReplay: false,
      retriesRemaining: 2,
      message: 'ok'
    };

    effects.retryTransaction$.subscribe((action) => {
      expect(action).toEqual(TransactionsActions.retryTransactionSuccess({ result }));
      done();
    });

    actions$.next(TransactionsActions.retryTransaction({ id: 't1', idempotencyKey: 'idem-123' }));
    const req = http.expectOne(`${environment.apiUrl}/transactions/t1/retry`);
    expect(req.request.method).toBe('POST');
    expect(req.request.headers.get('Idempotency-Key')).toBe('idem-123');
    req.flush(result);
  });

  it('reloads detail and list and shows a notification after a successful retry', () => {
    const dispatched: Action[] = [];
    effects.retrySuccess$.subscribe((action) => dispatched.push(action));
    const result = { transactionId: 't1', transactionReference: 'PAY-TEST-0001', succeeded: true, idempotentReplay: false, attempt: { outcomeMessage: 'ok' } } as RetryResult;

    actions$.next(TransactionsActions.retryTransactionSuccess({ result }));

    expect(notifications.success).toHaveBeenCalled();
    expect(dispatched).toEqual([
      TransactionsActions.loadTransaction({ id: 't1' }),
      TransactionsActions.loadTransactions()
    ]);
  });
});

describe('ExceptionsEffects', () => {
  let actions$: Subject<Action>;
  let effects: ExceptionsEffects;
  let http: HttpTestingController;
  let notifications: jasmine.SpyObj<NotificationService>;
  let router: jasmine.SpyObj<Router>;

  beforeEach(() => {
    actions$ = new Subject<Action>();
    notifications = jasmine.createSpyObj<NotificationService>('NotificationService', ['success', 'error', 'info']);
    router = jasmine.createSpyObj<Router>('Router', ['navigate', 'navigateByUrl']);

    TestBed.configureTestingModule({
      imports: [HttpClientTestingModule],
      providers: [
        ExceptionsEffects,
        ExceptionService,
        provideMockActions(() => actions$),
        provideMockStore({ initialState: { exceptions: { ...initialExceptionsState, query: defaultExceptionQuery } } }),
        { provide: NotificationService, useValue: notifications },
        { provide: Router, useValue: router }
      ]
    });

    effects = TestBed.inject(ExceptionsEffects);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('loads exceptions with the current query', (done) => {
    const result: PagedResult<ExceptionItem> = { items: [], page: 1, pageSize: 10, totalCount: 0, totalPages: 0 };
    effects.loadExceptions$.subscribe((action) => {
      expect(action).toEqual(ExceptionsActions.loadExceptionsSuccess({ result }));
      done();
    });

    actions$.next(ExceptionsActions.loadExceptions());
    const req = http.expectOne((r) => r.url === `${environment.apiUrl}/exceptions`);
    expect(req.request.params.get('page')).toBe('1');
    req.flush(result);
  });

  it('creates an exception and emits a created mutation success', (done) => {
    effects.createException$.subscribe((action) => {
      expect(action).toEqual(ExceptionsActions.exceptionMutationSuccess({ id: 'e1', created: true, message: 'Exception EXC-2026-0009 created.' }));
      done();
    });

    actions$.next(
      ExceptionsActions.createException({
        request: { transactionId: 't1', category: 'TechnicalFailure', severity: 'High', description: 'Test exception' }
      })
    );
    const req = http.expectOne(`${environment.apiUrl}/exceptions`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body.description).toBe('Test exception');
    req.flush({ id: 'e1', exceptionCode: 'EXC-2026-0009' });
  });

  it('maps an invalid exception transition (409) to a mutation failure', (done) => {
    effects.updateStatus$.subscribe((action) => {
      expect(action.type).toBe(ExceptionsActions.exceptionMutationFailure.type);
      expect((action as ReturnType<typeof ExceptionsActions.exceptionMutationFailure>).error).toContain('cannot change');
      done();
    });

    actions$.next(ExceptionsActions.updateExceptionStatus({ id: 'e1', status: 'Open' }));
    const req = http.expectOne(`${environment.apiUrl}/exceptions/e1/status`);
    req.flush({ detail: 'Exception status cannot change from Investigating to Open.' }, { status: 409, statusText: 'Conflict' });
  });

  it('navigates to the new exception, notifies and reloads after a created mutation', () => {
    const dispatched: Action[] = [];
    effects.mutationSuccess$.subscribe((action) => dispatched.push(action));

    actions$.next(ExceptionsActions.exceptionMutationSuccess({ id: 'e1', created: true, message: 'Exception created.' }));

    expect(notifications.success).toHaveBeenCalledWith('Exception created.');
    expect(router.navigate).toHaveBeenCalledWith(['/exceptions', 'e1']);
    expect(dispatched).toEqual([
      ExceptionsActions.loadException({ id: 'e1' }),
      ExceptionsActions.loadExceptions()
    ]);
  });

  it('shows an error notification on mutation failure', () => {
    effects.mutationFailure$.subscribe();
    actions$.next(ExceptionsActions.exceptionMutationFailure({ error: 'Assignment failed.' }));
    expect(notifications.error).toHaveBeenCalledWith('Assignment failed.');
  });

  it('loads a single exception detail', (done) => {
    const detail = { exception: { id: 'e1' }, notes: [], history: [], allowedNextStatuses: [] };
    effects.loadException$.subscribe((action) => {
      expect(action).toEqual(ExceptionsActions.loadExceptionSuccess({ detail: detail as never }));
      done();
    });
    actions$.next(ExceptionsActions.loadException({ id: 'e1' }));
    const req = http.expectOne(`${environment.apiUrl}/exceptions/e1`);
    req.flush(detail);
  });
});
