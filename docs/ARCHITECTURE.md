# Architecture

BankOps 360 is a three-tier web application: an Angular single-page application, a stateless ASP.NET Core REST API, and a PostgreSQL database. The project is deliberately layered so that each concern (domain rules, use cases, persistence, HTTP) can be tested and explained on its own.

> All data is synthetic and all payment processing is simulated. Nothing in this system connects to a real bank or payment network.

## 1. System overview

```mermaid
flowchart LR
    User["Operations user<br/>(browser)"] -->|"HTTPS"| FE["Angular 15 SPA<br/>Vercel (or localhost:4200)"]
    FE -->|"REST /api/v1<br/>Cookie bankops360.auth<br/>X-XSRF-TOKEN on writes"| API["ASP.NET Core 8 Web API<br/>Render Docker (or localhost:5000)"]
    API -->|"EF Core 8 + Npgsql"| DB[("PostgreSQL<br/>Render / external")]
    API -->|"In-memory rate limits<br/>Serilog console logs"| Runtime["ASP.NET Core runtime"]
    API --> Sim["DeterministicPaymentSimulator<br/>(in-process, no external calls)"]
    API --> Identity["ASP.NET Core Identity<br/>users + roles in same database"]
    CI["GitHub Actions"] -.->|"build + test"| FE
    CI -.->|"build + test"| API
```

- The browser never talks to the database. All reads and writes go through the API.
- The API stores Identity users, roles and operational data in the same PostgreSQL database.
- Payment retries are evaluated by an in-process deterministic simulator. No outbound network call is made when a payment is retried.
- Settlement files are uploaded **to** the API (`multipart/form-data`); the API validates and stores the parsed records.

## 2. Backend layers

The solution `backend/BankOps360.sln` follows a clean-architecture style with one project per layer:

| Project | Responsibility | Depends on |
| --- | --- | --- |
| `BankOps360.Domain` | Entities, enums, domain rules (`PaymentPolicy`, `ExceptionPolicy`, `PaymentLifecycle`), domain exceptions. No framework references. | — |
| `BankOps360.Application` | DTOs, FluentValidation validators, service interfaces, application services (transactions, exceptions, retries, reconciliation, dashboard, audit), the deterministic simulator, mapping extensions. | Domain |
| `BankOps360.Infrastructure` | EF Core `AppDbContext`, entity configuration, migrations, `DbSeeder`, Identity (`ApplicationUser`, `CurrentUser`, `AuthenticationService`, `IdentityService`), `ConnectionStringHelper`, dependency injection. | Application, Domain |
| `BankOps360.API` | Controllers, middleware (`ExceptionHandlingMiddleware`, `CsrfValidationMiddleware`), cookie/antiforgery/CORS/rate-limit/Swagger configuration, `/health`, `Program.cs`. | Infrastructure, Application |

Rules that live in the Domain layer are reused by both API code and tests:

- `PaymentPolicy`: allowed payment status transitions, `MaxRetryAttempts = 3`, `IsRetryEligible(status, existingAttempts)` (only `Failed` payments with fewer than 3 attempts).
- `ExceptionPolicy`: allowed exception status transitions, open/terminal status definitions, default category from a failure reason, default severity per category.
- `PaymentLifecycle`: applies a payment transition and creates the matching `TransactionStatusHistory` row.

Application services enforce authorisation-related business rules (for example "only analysts can be assigned"), persistence invariants and audit logging. Controllers stay thin: model binding, `[Authorize]` roles, calling one service method, returning a DTO.

## 3. Frontend layers

| Area | Location | Notes |
| --- | --- | --- |
| Core | `frontend/src/app/core` | Typed models mirroring API DTOs, API services, HTTP interceptors (credentials, errors), route guards (`AuthGuard`, `RoleGuard`), layout shell, formatting helpers |
| Store | `frontend/src/app/store` | NgRx root (`app` UI state, `auth`), lazily registered feature slices (`dashboard`, `transactions`, `exceptions`) |
| Shared | `frontend/src/app/shared` | `SharedModule` with Material modules, status/severity badges, stat cards, empty state, pagination, timelines, dependency-free SVG charts, money pipe, form validators |
| Features | `frontend/src/app/features` | Lazy-loaded route modules: auth/login, dashboard, transactions (list + detail), exceptions (list + detail + create dialog), payment-retries, reconciliation, audit-trail, user-management |

NgRx is used for the data-heavy and stateful parts (authentication session, dashboard aggregates, transaction paging/query state, exception workflow). Reconciliation, audit trail, payment retries and user management use local component state with the API services. This mix is a deliberate trade-off described in [DEVELOPMENT_DECISIONS.md](DEVELOPMENT_DECISIONS.md).

More detail: [FRONTEND.md](FRONTEND.md).

## 4. Authentication, session and CSRF

- **Authentication:** ASP.NET Core Identity with cookie authentication. Cookie name `bankops360.auth`, `HttpOnly`, 8-hour sliding expiration. Unauthenticated API requests return `401`, forbidden requests return `403` (no HTML redirects).
- **Roles:** `Administrator`, `OperationsAnalyst`, `Auditor`. Controllers use `[Authorize(Roles = ...)]`; the "operations" roles constant is `Administrator,OperationsAnalyst`.
- **CSRF:** ASP.NET Core antiforgery with header `X-XSRF-TOKEN` and cookie `XSRF-TOKEN` (`HttpOnly=false` so Angular can read it). `CsrfValidationMiddleware` validates unsafe methods (`POST`, `PUT`, `PATCH`, `DELETE`) for authenticated requests, except `/api/v1/auth/login` and `/api/v1/auth/csrf`.
- **Frontend flow:** `APP_INITIALIZER` calls `GET /api/v1/auth/csrf` (sets the antiforgery cookie), then `GET /api/v1/auth/me` (restores the session from the cookie). `HttpClientXsrfModule` copies `XSRF-TOKEN` into the `X-XSRF-TOKEN` header. A `CredentialsInterceptor` sets `withCredentials` for API URLs.
- **Production cookies:** when `ASPNETCORE_ENVIRONMENT=Production`, defaults are `SameSite=None` and `Secure=Always` so the Vercel frontend can send cookies to the Render API. Local HTTP development uses `SameSite=Lax` and `SameAsRequest`.
- **Rate limiting:** fixed-window per IP: `auth` policy 20 requests/minute (login), `sensitive` policy 60 requests/minute (retries, CSV import). Rejections return `429` with a ProblemDetails body.

## 5. Error handling

- `ExceptionHandlingMiddleware` converts domain/application exceptions to RFC 7807 `ProblemDetails` JSON: validation → 400, unauthenticated → 401, forbidden → 403, not found → 404, conflict/invalid state → 409, unhandled → 500. `traceId` is included.
- The Angular `ErrorInterceptor` shows API `detail` messages as snackbars, ignores `/auth/login` (shown inline on the login form) and `/auth/me` (startup probe), dispatches `logoutSuccess` on `401` for other endpoints, and shows an "API is waking up" message for status `0`.
- The health endpoint `/health` reports database connectivity and returns `503` if the database cannot be reached.

## 6. Data flow examples

**Dashboard load:** component dispatches `loadDashboard()` → `DashboardEffects` calls `GET /dashboard/summary`, `/dashboard/transaction-trends?days=14`, `/dashboard/exception-breakdown`, `/dashboard/recent-activities?count=8` → reducers store results → selectors feed metric cards and SVG charts.

**Transaction search:** user changes filter → component dispatches `setTransactionQuery` → effect reloads the list with `GET /transactions?...` (server-side filtering, sorting and paging) → `loadTransactionsSuccess` updates items and total count.

**Exception mutation:** detail page dispatches e.g. `updateExceptionStatus` → effect calls `PUT /exceptions/{id}/status` → success action triggers a snackbar, reloads the detail (including notes, history and allowed next statuses) and reloads the list.

## 7. Design principles used

1. **Server is the source of truth.** Validation, role checks, state transitions, retry limits, idempotency and reconciliation matching are enforced in the API. UI restrictions are only convenience.
2. **Explicit state machines.** Payment and exception transitions are defined in one place and covered by unit tests.
3. **Audit everything that matters.** Logins, status changes, exception steps, retry attempts, imports and resolutions write append-only `AuditLogs` rows in the same transaction as the change.
4. **Idempotent startup and operations.** Migrations, seeding, retry replay and repeated reconciliations are safe to repeat.
5. **Testability.** Services are tested against SQLite in-memory; the API is tested through `WebApplicationFactory` with the same relational provider; the simulator is pure and deterministic.
6. **No hidden magic in the UI.** Charts are small SVG components without third-party chart libraries; the styling is a small SCSS design system on top of Angular Material.

## 8. Known architectural limits

- Single API instance assumptions: in-memory rate limiting and default Identity data protection keys. Multi-instance deployment would need a distributed cache and a shared key ring.
- CSV reconciliation is synchronous inside the request. Suitable for small synthetic files, not for large settlement batches.
- Simulation is deterministic and simple by design (see [BUSINESS_WORKFLOWS.md](BUSINESS_WORKFLOWS.md)); it is not a payment gateway.
- No refresh tokens, MFA, password reset or email delivery; accounts are managed by an administrator for the demo.
