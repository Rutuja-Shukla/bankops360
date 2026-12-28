import { TestBed } from '@angular/core/testing';
import { HTTP_INTERCEPTORS, HttpClient, HttpErrorResponse } from '@angular/common/http';
import { HttpClientTestingModule, HttpTestingController } from '@angular/common/http/testing';
import { provideMockStore } from '@ngrx/store/testing';
import { Store } from '@ngrx/store';
import { ErrorInterceptor } from './error.interceptor';
import { CredentialsInterceptor } from './credentials.interceptor';
import { NotificationService } from '../services/notification.service';
import { logoutSuccess } from '../../store/auth/auth.actions';
import { environment } from '../../../environments/environment';
import { AppState } from '../../store/app/app.state';

describe('ErrorInterceptor and CredentialsInterceptor', () => {
  let http: HttpClient;
  let controller: HttpTestingController;
  let notifications: jasmine.SpyObj<NotificationService>;

  beforeEach(() => {
    notifications = jasmine.createSpyObj<NotificationService>('NotificationService', ['success', 'error', 'info']);
    TestBed.configureTestingModule({
      imports: [HttpClientTestingModule],
      providers: [
        provideMockStore({ initialState: { auth: { user: null, loading: false, error: null, initialized: true } } }),
        { provide: HTTP_INTERCEPTORS, useClass: CredentialsInterceptor, multi: true },
        { provide: HTTP_INTERCEPTORS, useClass: ErrorInterceptor, multi: true },
        { provide: NotificationService, useValue: notifications }
      ]
    });
    http = TestBed.inject(HttpClient);
    controller = TestBed.inject(HttpTestingController);
  });

  afterEach(() => controller.verify());

  it('sends API requests with credentials and leaves other requests unchanged', () => {
    http.get(`${environment.apiUrl}/transactions`).subscribe();
    const apiReq = controller.expectOne(`${environment.apiUrl}/transactions`);
    expect(apiReq.request.withCredentials).toBeTrue();
    apiReq.flush({});

    http.get('https://example.com/public').subscribe();
    const externalReq = controller.expectOne('https://example.com/public');
    expect(externalReq.request.withCredentials).toBeFalse();
    externalReq.flush({});
  });

  it('dispatches logoutSuccess on a 401 from a non-auth endpoint', () => {
    const store = TestBed.inject(Store<AppState>);
    const dispatchSpy = spyOn(store, 'dispatch');

    http.get(`${environment.apiUrl}/transactions`).subscribe({ error: () => undefined });
    const req = controller.expectOne(`${environment.apiUrl}/transactions`);
    req.flush({ title: 'Unauthorized' }, { status: 401, statusText: 'Unauthorized' });

    expect(dispatchSpy).toHaveBeenCalledWith(logoutSuccess());
    expect(notifications.error).not.toHaveBeenCalled();
  });

  it('shows a notification with the API problem detail and rethrows the error', () => {
    let caught: HttpErrorResponse | undefined;
    http.get(`${environment.apiUrl}/exceptions/e1/status`).subscribe({ error: (error) => (caught = error) });

    const req = controller.expectOne(`${environment.apiUrl}/exceptions/e1/status`);
    req.flush({ detail: 'Exception status cannot change from Resolved to Open.' }, { status: 409, statusText: 'Conflict' });

    expect(caught?.status).toBe(409);
    expect(notifications.error).toHaveBeenCalledWith('Exception status cannot change from Resolved to Open.');
  });

  it('does not show a notification for login failures (shown inline on the login page)', () => {
    http.post(`${environment.apiUrl}/auth/login`, {}).subscribe({ error: () => undefined });
    const req = controller.expectOne(`${environment.apiUrl}/auth/login`);
    req.flush({ detail: 'Invalid email or password.' }, { status: 401, statusText: 'Unauthorized' });

    expect(notifications.error).not.toHaveBeenCalled();
  });

  it('does not show a notification when the startup session probe fails', () => {
    http.get(`${environment.apiUrl}/auth/me`).subscribe({ error: () => undefined });
    const req = controller.expectOne(`${environment.apiUrl}/auth/me`);
    req.flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(notifications.error).not.toHaveBeenCalled();
  });

  it('shows an offline message when the API cannot be reached (status 0)', () => {
    http.get(`${environment.apiUrl}/dashboard/summary`).subscribe({ error: () => undefined });
    const req = controller.expectOne(`${environment.apiUrl}/dashboard/summary`);
    req.error(new ProgressEvent('error'), { status: 0, statusText: 'Unknown Error' });

    expect(notifications.error).toHaveBeenCalledWith('The API is unavailable. It may be waking up. Please try again in a moment.');
  });
});
