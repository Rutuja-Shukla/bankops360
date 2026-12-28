# Interview Guide

This guide helps you present BankOps 360 and answer follow-up questions. Keep the first thing you say clear: **it is a portfolio demonstration with synthetic data and simulated payment processing**.

## 1. 60-second pitch

> "BankOps 360 is a payment operations and exception management platform. It has an Angular 15 frontend with NgRx and Angular Material, a .NET 8 Web API following a layered architecture (Domain, Application, Infrastructure, API), and PostgreSQL through EF Core. Operations analysts investigate failed payments, move exceptions through a guarded workflow, retry failed payments through a deterministic simulator with idempotency keys, and reconcile settlement CSV files against internal payments. Auditors get read-only access and an append-only audit trail. Authentication uses ASP.NET Core Identity cookies with CSRF protection, and roles are enforced on the server. The backend has 62 unit and 11 integration tests, and the frontend has 84 Karma specs; CI runs both on GitHub."

## 2. Demo script (when the app is running)

1. Sign in as the Operations Analyst (`analyst@bankops360.demo`).
2. Dashboard: point out metrics are aggregated by the API, plus trends and breakdowns.
3. Transactions: filter `Failed`, open one, show the history timeline and the simulated retry button.
4. Open an exception for that payment, assign it, change priority, add a note, move it to Investigating and resolve it with a reason.
5. Go back to the payment and run a simulated retry: show the attempt number, the `Idempotency-Key`, and that no new payment is created. Retry again until the limit of 3 is reached.
6. Reconciliation: upload `sample-data/settlement-records.csv`, show the discrepancy results, resolve one.
7. Audit trail: filter by entity or action and show the entries from the steps above.
8. Sign out, sign in as the Auditor: show read-only behaviour, then as Administrator: show user management.

## 3. Architecture questions

**Why this layering?**
Domain has rules only (payment policy, exception policy). Application has use cases and validators. Infrastructure has EF Core and Identity. API has controllers and middleware. Domain rules can be unit tested without a database; the API only wires things together.

**How does the frontend state work?**
Root store has `app` (sidebar UI) and `auth` (session). Feature modules register `dashboard`, `transactions` and `exceptions` with `forFeature`. Components dispatch actions; effects call services; reducers store results; selectors feed templates through `async` pipe. Reconciliation, audit, retries and users use services with local state because they are single-action views and a store slice would not earn its keep.

**Why NgRx only for some features?**
State that is shared, paged, or has multi-step mutations benefits from actions/effects/reducers. Simple read views with one action are clearer with a service and local state. I can explain the trade-off either way.

**How does authentication work across Vercel and Render?**
Login posts to the API and receives an HttpOnly cookie (`bankops360.auth`, 8h sliding). In production the cookie is `SameSite=None; Secure` because the frontend and API are on different sites. Angular sends `withCredentials` for API URLs. At startup the app fetches a CSRF token and calls `/auth/me`. Unauthenticated API calls return 401 (no HTML redirect) and the interceptor clears the client session.

**What is the CSRF design?**
Double-submit with ASP.NET Core antiforgery: the `XSRF-TOKEN` cookie is readable by Angular, which copies it into the `X-XSRF-TOKEN` header. A middleware validates unsafe methods for authenticated callers, skipping only `/auth/login` and `/auth/csrf`. That protects cookie-authenticated writes on a cross-site deployment.

**How is authorisation enforced?**
Roles in the cookie claims plus `[Authorize(Roles = ...)]` on controllers/actions. Ops actions (exceptions, retries, reconciliation import/resolve) allow Administrator and OperationsAnalyst. Audit allows Administrator and Auditor. User management is Administrator only, except `GET /users/analysts` which ops roles need for assignment. The UI hides buttons for roles, but the API is the enforcement point.

## 4. Payment retry questions

**How do you prevent duplicate retries?**
Two unique indexes in the database: `(TransactionId, IdempotencyKey)` and `(TransactionId, AttemptNumber)`. The service checks for an existing attempt with the same key first and returns the stored result with `idempotentReplay: true`. Insert, status update, history, exception change and audit logging run in one database transaction. A replay creates nothing new.

**Why not rely on the frontend disabling the button?**
Network timeouts and double clicks happen after the request leaves the browser. The key is generated per click in the Angular service (`newIdempotencyKey()`), and the server treats the key as the identity of the request.

**How does the simulator work and why deterministic?**
`DeterministicPaymentSimulator` maps category + attempt number to success or failure. For example, `ProcessingTimeout` succeeds on attempt 1, `InsufficientFunds` fails on attempt 1 and succeeds on attempt 2, `InvalidBeneficiary` always fails. Determinism makes tests reliable and demos repeatable. It is clearly labelled as simulated in the API and UI.

**What happens to exceptions on retry?**
If the retry succeeds, the payment becomes `Completed` (with history) and open exceptions for it are resolved automatically. If it fails, the payment stays `Failed` and an exception is created only if none is open. Every attempt writes audit entries.

## 5. Exception workflow questions

**How is the workflow enforced?**
`ExceptionPolicy` defines allowed transitions. Open → Assigned via assignment; Assigned → Open when unassigned; Investigating, PendingApproval, Resolve and Reject follow the matrix. `Resolved` is terminal and only reachable through `/resolve` with a reason and notes. `Rejected` can be reopened to `Open`. Invalid transitions return `409`.

**Can two open exceptions exist for one payment?**
No. Creating an exception when an open one already exists returns `409`. Auto-creation on retry failure also checks for an open exception first.

**How is history shown?**
From audit log rows for the exception entity (`ExceptionCreated`, `ExceptionAssigned`, `ExceptionPriorityChanged`, `ExceptionStatusChanged`, `ExceptionNoteAdded`, `ExceptionResolved`), combined with notes in the detail response.

## 6. Reconciliation questions

**Walk me through CSV matching.**
The file must have the exact header and valid rows; if any row is invalid the whole file is rejected with the row number and problem. Valid rows are stored as `SettlementRecord`s with an import batch ID. For each record: duplicate external reference (in the file or an earlier import) → `PendingReview`; unknown transaction reference → `MissingInternalTransaction`; amount or currency mismatch → `AmountMismatch`; internal payment not `Completed` → `PendingReview`; otherwise `Matched`. Completed payments in the file's settlement-date window with no settlement record → `MissingSettlementRecord`. Discrepancies can be resolved manually with a note.

**Why not edit internal transactions to fix mismatches?**
Reconciliation should report differences, not silently change the ledger. Resolving records who resolved it, when and why in the audit trail.

## 7. Database and testing questions

**Why SQLite in tests and PostgreSQL in production?**
SQLite in-memory gives fast, isolated tests without external services. The limitation is provider differences. I reduced the risk by keeping queries provider-neutral: for example, sorting by a decimal casts to `double` because SQLite cannot order by decimal, and the dashboard aggregates in memory after a minimal projection. The production provider is PostgreSQL only. I have not run the migration against PostgreSQL in this environment; the first local `docker compose up` or Render deploy is the place to verify it.

**What is the audit append-only guarantee?**
No update/delete endpoints, and `AppDbContext.SaveChangesAsync` throws if any tracked `AuditLog` is modified or deleted. Operators and auditors read it through a filtered, paged endpoint.

**What do the tests cover?**
Backend: domain rules, validators, exception service, retry service and idempotency, simulator, reconciliation parsing and matching, dashboard/audit services, and HTTP integration tests with roles and CSRF through `WebApplicationFactory`. Frontend: reducers/selectors, effects (success/failure paths), guards, interceptors, API services, validators, badges, dashboard, transaction list and exception list. I state plainly what is not tested: several frontend detail pages and live PostgreSQL/Docker/deployment.

## 8. Challenges you can talk about

- **Making the model work on both PostgreSQL and SQLite:** decimal ordering fails on SQLite; fixed by casting to double in the amount sort and aggregating dashboard metrics in memory.
- **Cookie + CSRF across origins:** required `SameSite=None; Secure`, `withCredentials`, an explicit CSRF bootstrap (`/auth/csrf`), a middleware that skips login and csrf endpoints, and an interceptor that avoids noisy error messages for `/auth/me` probes.
- **Idempotent retries under concurrency:** service check plus unique indexes and a single DB transaction.
- **Seeding that stays usable over time:** dates are anchored to `DateTime.UtcNow`, and the seeder skips operational data if transactions already exist, while still ensuring demo users.
- **Deterministic simulator:** replaced randomness with a rule table so tests and demo steps are repeatable.

## 9. Known limitations (say them before you are asked)

- Not production-ready: demo passwords documented, in-memory rate limits and data protection keys, no MFA or password reset.
- Payment processing and retries are simulated; no external integrations.
- Reconciliation CSV processing is synchronous and intended for small files.
- PostgreSQL migration, Docker image, CI workflows and Vercel/Render deployment were not executed in the verification environment; only builds, backend tests and frontend tests were run.
- Frontend automated tests do not cover every page (see [TESTING.md](TESTING.md)).

## 10. Likely follow-up improvements

- PostgreSQL-backed integration tests with Testcontainers.
- Frontend specs for the detail/reconciliation/audit/users components and a Playwright smoke test.
- Distributed cache for rate limiting and persisted data protection keys for multi-instance deployments.
- Background processing for large settlement files, with progress reporting.
- Refreshable demo data or a "reset demo" admin action.
- Accessibility audit and automated visual regression on the main screens.
