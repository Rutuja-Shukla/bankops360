# Testing

This page describes the test strategy, how to run the tests, and the **actual results** observed in this workspace. It also lists what was not verified.

## 1. Verified results (last run)

Environment: Windows, Git Bash, .NET SDK 8.0.425, Node v22.14.0, npm 10.9.2, Chrome (headless) at `C:\Program Files\Google\Chrome\Application\chrome.exe`.

| Check | Command | Result |
| --- | --- | --- |
| Backend build | `cd backend && dotnet build BankOps360.sln` | Succeeded (0 errors) |
| Backend tests | `cd backend && dotnet test BankOps360.sln` | **UnitTests: 62 passed, 0 failed. IntegrationTests: 11 passed, 0 failed.** Both test projects built and ran. |
| Frontend production build | `cd frontend && npx ng build --configuration production` | Succeeded. Initial total 849.93 kB raw / 191.87 kB estimated transfer; 8 lazy feature chunks emitted. |
| Frontend unit tests | `cd frontend && CHROME_BIN="<path to chrome.exe>" npx ng test --watch=false --browsers=ChromeHeadless` | **84 specs, 84 passed, 0 failed** (10 spec files). |
| Frontend unit tests (CI command) | `npx ng test --watch=false --browsers=ChromeHeadlessNoSandbox` | Not run locally (the `ChromeHeadless` launcher worked without it). The custom launcher is configured in `karma.conf.js` for CI. |

## 2. What was NOT verified here

These items could not be executed in the verification environment and must be treated as unverified until you run them:

- **Real PostgreSQL:** Docker Desktop was not running and PostgreSQL was not installed locally, so the EF Core migration, startup seeding, dashboard aggregates and reconciliation queries were **not** executed against a real PostgreSQL server. Tests use SQLite in-memory with the same model and provider-neutral queries.
- **Docker build / `docker compose up`:** not run because the Docker daemon was unavailable. `backend/Dockerfile`, `.dockerignore` and `docker-compose.yml` were written but not built here.
- **Live API + browser flow:** the API was not started against a database, so no manual click-through of login, dashboard, transactions, exceptions, retries, reconciliation, audit or users was done. Frontend behaviour is covered by the component/effects/guard/interceptor/service unit tests listed below.
- **GitHub Actions workflows:** written but never executed on GitHub.
- **Vercel and Render deployments:** not deployed. Deployment steps are documented from the project configuration.
- **Screenshots:** none taken.

## 3. Backend tests

```bash
cd backend
dotnet restore BankOps360.sln
dotnet build BankOps360.sln
dotnet test BankOps360.sln
# optionally filter:
dotnet test BankOps360.sln --filter FullyQualifiedName~UnitTests
```

### Unit tests (`backend/tests/BankOps360.UnitTests`, 62 tests)
- Domain rules: payment transitions and retry eligibility (`PaymentPolicy`), retry limit of 3, exception transition matrix and terminal states (`ExceptionPolicy`), category/severity mapping, `PaymentLifecycle` history creation.
- Request validators (FluentValidation): login, create exception, assign, status, severity, note, resolve, resolve reconciliation, create user, change role.
- Application services against SQLite in-memory with a real `AppDbContext`:
  - Exceptions: creation code format (`EXC-{year}-{seq:D4}`), single open exception rule, assignment rules, status transitions, notes, resolve, automatic creation on failed payment.
  - Payment retries: eligibility, attempt numbering, idempotent replay (same key returns the original result), duplicate attempt protection, success sets `Completed` and resolves open exceptions, failure creates an exception only when none is open, audit entries, no duplicate transaction rows.
  - Deterministic simulator: each category and attempt number maps to the documented outcome.
  - Reconciliation: CSV parsing and validation (bad header, bad rows, amounts, dates, statuses), duplicate detection, matching classifications, missing settlement records, manual resolve rules.
  - Dashboard and audit aggregation/search.

### Integration tests (`backend/tests/BankOps360.IntegrationTests`, 11 tests)
`BankOpsFactory` hosts the real API pipeline with `WebApplicationFactory<Program>` and replaces the database with SQLite in-memory (`Database:Provider=Sqlite`, `EnsureCreated=true`, `ApplyMigrationsOnStartup=false`, seeding on). Tests exercise HTTP requests through authentication, role checks, CSRF middleware and controllers — for example login/`me`, role-protected endpoints returning `401`/`403`, a full retry round trip with idempotency, reconciliation import and resolve, and audit read access.

> Tests use SQLite rather than PostgreSQL. Queries are kept provider-neutral so the same code runs on both. This was a deliberate decision, described in [DEVELOPMENT_DECISIONS.md](DEVELOPMENT_DECISIONS.md).

## 4. Frontend tests

```bash
cd frontend
# Windows (Git Bash): point CHROME_BIN at Chrome
CHROME_BIN="/c/Program Files/Google/Chrome/Application/chrome.exe" npx ng test --watch=false --browsers=ChromeHeadless

# CI / Linux root environments
npx ng test --watch=false --browsers=ChromeHeadlessNoSandbox
```

Karma config (`frontend/karma.conf.js`) defines `ChromeHeadless` and `ChromeHeadlessNoSandbox` custom launchers. The `npm test` script runs `ng test --watch=false --browsers=ChromeHeadless`.

The 10 spec files (84 specs):

| Spec file | Covers |
| --- | --- |
| `store/auth/auth.reducer.spec.ts` | Auth reducer transitions and selectors (`isAuthenticated`, `canOperate`, `isAdmin`) |
| `store/transactions/transactions.reducer.spec.ts` | Dashboard, transactions and exceptions reducers + selectors (loading, success, failure, query merge, detail, retry, saving states) |
| `store/transactions/transactions.effects.spec.ts` | List load with current query, list failure, query-change reload, retry with `Idempotency-Key` header, success/failure side effects; exception load, create, invalid transition `409`, created navigation + notifications, detail load |
| `core/guards/auth.guard.spec.ts` | `AuthGuard` authentication redirect; `RoleGuard` allowed role, forbidden redirect to dashboard, anonymous redirect, no-role routes |
| `core/interceptors/error.interceptor.spec.ts` | `CredentialsInterceptor` on API vs external URLs; `ErrorInterceptor` `401` logout dispatch, problem-detail snackbar, login/me silence, offline message |
| `core/services/api-services.spec.ts` | Query parameter building, retry header, auth calls, exception status/resolve payloads, multipart CSV upload, users/analysts endpoints |
| `shared/shared.spec.ts` | `noWhitespaceValidator`, `trimmedMinLength`, `strongPasswordValidator`, `enumLabel`, `extractErrorMessage`, `newIdempotencyKey`; status badges for payment, reconciliation and resolved states; severity badge |
| `features/dashboard/dashboard.component.spec.ts` | Initial dispatch, metric cards from API data, failed payments and high-priority exceptions, loading state, error + retry, empty states |
| `features/transactions/transaction-list/transaction-list.component.spec.ts` | Rows, badges and `MoneyPipe`, loading, empty, error + retry, search/filter/sort/paging dispatches, date filter conversion, clear filters |
| `features/exceptions/exception-list/exception-list.component.spec.ts` | Rows, analyst create button opens dialog, auditor read-only notice and hidden actions, loading, empty, error, filter dispatches |

Not covered by automated frontend tests: transaction detail, exception detail, payment retries, reconciliation, audit trail, user management components, layout navigation and the login form. They are compiled by the production build and their services/effects are covered indirectly, but there are no dedicated specs.

## 5. CI

- `.github/workflows/backend-ci.yml`: Ubuntu, .NET 8, restore → build Release → test (all test projects).
- `.github/workflows/frontend-ci.yml`: Ubuntu, Node 20, `npm ci --legacy-peer-deps`, production build, Karma tests with `ChromeHeadlessNoSandbox`.

Both trigger on pushes to `main` and pull requests touching their folder. They were not executed on GitHub during this verification.
