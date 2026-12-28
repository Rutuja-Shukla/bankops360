# Development Decisions

This document records the main decisions, why they were made, and the trade-offs. It is written to be useful in a code review or interview.

## 1. Scope and honesty

- The project is a **demonstration**: synthetic data, simulated payment processing, documented demo passwords.
- The build prompt required an end-to-end working project. The verification environment had no Docker daemon and no PostgreSQL, so the project is verified by **backend unit + integration tests (SQLite in-memory)**, a **production frontend build**, and **frontend Karma tests**. Real PostgreSQL, Docker, live browser flow, CI workflows and Vercel/Render deployments were not run here and are documented as unverified. This is stated in the README, TESTING.md and the API docs.

## 2. Database provider: PostgreSQL in the app, SQLite in tests

- **Decision:** `AddBankOps360(connectionString)` uses Npgsql only. Tests replace the DbContext with SQLite in-memory (`Database:Provider=Sqlite`, `EnsureCreated=true`).
- **Why:** PostgreSQL is the required production database and is available on free tiers. SQLite in-memory keeps tests fast, isolated and runnable anywhere.
- **Trade-off:** provider differences. Mitigations:
  - Amount sorting casts decimal to `double` (`(double)t.Amount`) because SQLite lacks decimal ordering.
  - Dashboard aggregates load minimal projections and aggregate in memory.
  - Enum values are stored as strings and `decimal(18,2)` is configured in the model so both providers behave the same.
  - The EF migration targets PostgreSQL and was generated with the Npgsql provider; it was not applied to a real PostgreSQL server in this environment.

## 3. Single connection-string strategy

- **Decision:** one setting, `ConnectionStrings:DefaultConnection` / `ConnectionStrings__DefaultConnection`. `ConnectionStringHelper.Normalize` converts `postgres://` URLs to Npgsql key=value form.
- **Why:** Render, Neon and similar providers hand out URLs or key=value strings; one normalization point avoids two configuration paths.
- **Trade-off:** the normalizer must cover URL options (for example `sslmode`). It was unit tested for the common forms; unusual provider options should be checked on first deploy.

## 4. Authentication: Identity cookie, not JWT

- **Decision:** ASP.NET Core Identity with cookie authentication (`bankops360.auth`, HttpOnly, 8 hours sliding), 401/403 API responses instead of redirects.
- **Why:** the app is a same-session back-office SPA with one API; cookies with HttpOnly avoid storing tokens in JavaScript and keep Identity's password hashing and role management.
- **Trade-off:** cross-site cookies need `SameSite=None; Secure` in production and CSRF protection. This is implemented and documented. JWTs would avoid CSRF but need token storage and refresh handling, which is more surface for this demo.

## 5. CSRF: antiforgery cookie + `X-XSRF-TOKEN` header

- **Decision:** ASP.NET Core antiforgery with `XSRF-TOKEN` cookie (`HttpOnly=false`) and `X-XSRF-TOKEN` header, validated by `CsrfValidationMiddleware` for authenticated unsafe requests, excluding `/auth/login` and `/auth/csrf`. Angular uses `HttpClientXsrfModule`.
- **Why:** matches Angular's built-in XSRF support and protects cookie-authenticated writes from cross-site request forgery.
- **Trade-off:** the app must fetch `/auth/csrf` before the first write (done at startup) and cookies must survive the cross-site setup.

## 6. Idempotent retries with database constraints

- **Decision:** `Idempotency-Key` header (max 100 chars) required. `PaymentRetryAttempt` has unique indexes on `(TransactionId, IdempotencyKey)` and `(TransactionId, AttemptNumber)`. Service check first, then a transaction that inserts the attempt, updates the payment, appends history, creates or resolves the exception and writes audit rows. Replays return the stored result with `idempotentReplay = true`.
- **Why:** safe under retries and double-submits; the database enforces the invariants even if the service is bypassed.
- **Trade-off:** the client must send a header; the Angular service generates a key and the effect passes it.

## 7. Deterministic simulator instead of random outcomes

- **Decision:** outcomes depend only on the failure reason category and attempt number (table in [BUSINESS_WORKFLOWS.md](BUSINESS_WORKFLOWS.md)).
- **Why:** stable tests and a repeatable demo; no external dependency.
- **Trade-off:** not realistic randomness. It is clearly labelled simulated.

## 8. State machines in the Domain layer

- **Decision:** `PaymentPolicy` and `ExceptionPolicy` own transitions, retry limit and default category/severity. `Resolved` is reachable only through `/resolve`.
- **Why:** business rules in one place, testable without the web or database; services and unit tests share the same rules.

## 9. Audit trail: append-only in the DbContext

- **Decision:** audit rows are added in the same transaction as the change; `SaveChangesAsync` rejects modifications and deletions of `AuditLog`. No update/delete endpoints. Audit viewing is restricted to Administrator and Auditor; `OperationsAnalyst` gets 403.
- **Why:** strong audit guarantee with little code; a clean separation between operator and auditor roles.
- **Trade-off:** in a real bank, an analyst may need to see related history; here they see exception-specific history in the exception detail, while the full trail is for auditors/admins.

## 10. Roles: three fixed roles, one role per user

- **Decision:** `Administrator`, `OperationsAnalyst`, `Auditor`. Operations writes allow Admin or Analyst. `GET /users/analysts` allows Admin and Analyst (needed for assignment). Last administrator cannot be demoted.
- **Why:** matches the required matrix and the assignment workflow. Hiding UI actions is only convenience; the API enforces.
- **Trade-off:** one role per user is simpler than multi-role; Identity supports more if needed.

## 11. Additional endpoints beyond the suggested list

- `PUT /exceptions/{id}/severity` — the required workflow includes changing priority; doing it through the generic status endpoint would mix concerns.
- `GET /payment-retries` — a list view of all retry attempts for the Payment retries screen (the per-transaction history endpoint remains).
- `GET /users/analysts` — assignment dropdown must work for Administrators and Operations Analysts; the full user list stays Administrator-only.
- `GET /auth/csrf` — bootstrap endpoint for the antiforgery cookie.
- `GET /reconciliation/{id}` — needed for the detail dialog.
- `GET /transactions/{id}/exceptions` and `/retry-history` — small read endpoints for completeness; the detail response already embeds them.

These are documented in [API_REFERENCE.md](API_REFERENCE.md).

## 12. Reconciliation design

- **Decision:** validate the entire CSV before storing anything; store each valid record with an `ImportBatchId`; classify per record with a fixed precedence (duplicate → missing reference → amount/currency mismatch → not completed → matched); add missing-settlement-record results for completed payments inside the file's settlement-date window; resolve discrepancies manually with required notes.
- **Why:** simple, explainable, all-or-nothing validation avoids partial imports from typos; keeping settlement records preserves an audit-able history.
- **Trade-off:** synchronous processing and an in-memory parse limit (2 MB file) are fine for the demo, not for production volumes. A re-uploaded file produces duplicates flagged as `PendingReview` rather than merging batches.

## 13. IDs and reference formats

- **Decision:** internal GUID primary keys for API routes; human-readable fields (`TransactionId` `TXN-…`, `ReferenceNumber` `PAY-YYYYMMDD-NNNN`, `ExceptionCode` `EXC-{year}-{seq:D4}`) for display, search and CSV references. Exception sequence uses the max existing sequence for the year + 1.
- **Why:** readable references for operations and deterministic seeds; GUIDs avoid exposing sequential keys.
- **Trade-off:** the exception sequence is computed in the service and protected by the unique index on `ExceptionCode` (a concurrent create could conflict and return an error rather than duplicate).

## 14. Seeding strategy

- **Decision:** `DbSeeder` anchors dates to `DateTime.UtcNow`, creates 120 payments with a fixed status pattern (`i % 10`), exceptions, retry attempts, settlement/reconciliation data and audit rows. If transactions already exist it skips operational data; users are always ensured. Demo password env vars override defaults only when set.
- **Why:** dashboard always shows recent activity; restarts do not duplicate data; the demo accounts work out of the box or with safer passwords in public deployments.
- **Trade-off:** demo passwords are documented. This is acceptable for a demo and called out in the README.

## 15. Frontend: NgRx where it earns its place, custom SCSS UI

- **Decision:** NgRx for auth, dashboard, transactions and exceptions; local state for reconciliation, audit, retries and users. A small SCSS design system on top of Angular Material (icons, dialogs, snackbars) instead of a heavy component library or chart library. Dependency-free SVG charts.
- **Why:** state with paging, filters, multi-step mutations and side effects benefits from explicit actions and effects; simple read views stay short. Custom SCSS keeps the bundle small (about 192 kB initial transfer) and the look consistent.
- **Trade-off:** more hand-written CSS and chart code to maintain; not every page has a dedicated spec.

## 16. Angular/npm version pinning

- **Decision:** Angular 15.2.10, Angular Material/CDK 15.2.9 (the latest 15.2.x patch published for Material/CDK), NgRx 15.4.0, RxJS 7.8.1, TypeScript 4.9.5. Install with `--legacy-peer-deps`.
- **Why:** required Angular 15 stack. On newer npm versions, Angular 15's peer ranges require legacy peer resolution. `@angular/cdk@15.2.10` and `@angular/material@15.2.10` do not exist, which is why they are pinned to `15.2.9`.
- **Trade-off:** `npm install` needs `--legacy-peer-deps` including on Vercel (set the install command). Node 22 worked locally; CI pins Node 20.

## 17. Error handling and UX decisions

- Central ProblemDetails from the API; central snackbar handling in Angular. Login errors are inline, so the interceptor stays silent for `/auth/login`; `/auth/me` 401 is a normal "not signed in" result and stays silent. Status `0` shows an "API is waking up" message that fits the Render free tier.
- Dashboard sections load independently so one slow query does not block the screen.
- Empty states, loading indicators and retry buttons on lists.

## 18. Testing approach

- Domain rules and services are tested first because that is where the business risk is. Integration tests go through the real HTTP pipeline. Frontend tests focus on reducers/selectors/effects, guards, interceptors and the list/dashboard components.
- Choices made to keep the tests reliable: deterministic simulator, fixed status pattern in seeds, test-friendly configuration flags (`EnsureCreated`, `ApplyMigrationsOnStartup`), `public partial class Program` for `WebApplicationFactory`.

## 19. Rate limiting

- **Decision:** built-in ASP.NET Core fixed-window limiter, per IP: login 20/min (`auth`), retry and CSV import 60/min (`sensitive`). 429 with ProblemDetails.
- **Why:** simple protection against brute force and abuse for a public demo without extra infrastructure.
- **Trade-off:** in-memory and per instance; resets on restart. Behind Render's proxy the client IP comes from `X-Forwarded-For` via forwarded headers; if that is not configured as expected, all users could share one partition. Check this on first production run.

## 20. Deployment choices

- **Vercel** for the SPA (static, global CDN, easy rewrites via `vercel.json`).
- **Render Docker web service** from `backend/Dockerfile` because the API needs a long-running process and startup migrations/seed. `render.yaml` includes an optional free PostgreSQL. Free limits (spin-down, database expiry) are documented with an external-database fallback.
- Frontend production API URL is compiled from `environment.prod.ts`; it is a placeholder that must be set before the Vercel build. This keeps the build simple (no runtime config fetch) at the cost of a redeploy when the API URL changes.

## 21. What I would do next with more time

- Run and fix anything found against real PostgreSQL, Docker and the hosted environment.
- Add Testcontainers-based PostgreSQL integration tests and a Playwright smoke test.
- Add specs for the remaining frontend pages.
- Persist Identity data protection keys and move rate limiting to a distributed store for multi-instance.
- Move CSV import into a background job with progress for large files.
