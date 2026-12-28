import { Injectable } from '@angular/core';
import { HttpEvent, HttpHandler, HttpInterceptor, HttpRequest } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';

/**
 * Sends the authentication cookie with every call to the BankOps 360 API.
 * The frontend (Vercel / localhost:4200) and API (Render / localhost:5000) are hosted separately,
 * so cross-origin credentials are required.
 */
@Injectable()
export class CredentialsInterceptor implements HttpInterceptor {
  intercept(req: HttpRequest<unknown>, next: HttpHandler): Observable<HttpEvent<unknown>> {
    if (req.url.startsWith(environment.apiUrl)) {
      return next.handle(req.clone({ withCredentials: true }));
    }
    return next.handle(req);
  }
}
