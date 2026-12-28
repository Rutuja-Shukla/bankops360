# Backend

The API is an **ASP.NET Core 8 Web API** in `backend/`. It uses EF Core 8 with PostgreSQL (Npgsql) in production and development, and SQLite in-memory for automated tests. All endpoints are versioned under `/api/v1`.

> Payments are **simulated**. No real payment network is called. See [BUSINESS_WORKFLOWS.md](BUSINESS_WORKFLOWS.md) for the simulator rules.

## 1. Projects

| Project | Description |
| --- | --- |
| `src/BankOps360.Domain` | Entities, enums, `Rules/PaymentPolicy.cs`, `Rules/ExceptionPolicy.cs`, `Rules/PaymentLifecycle.cs`, `Exceptions/DomainExceptions.cs` |
| `src/BankOps360.Application` | DTOs per module, `Validators/RequestValidators.cs`, `Common/PagedResult.cs`, interfaces, `Services/*` (TransactionService, ExceptionManagementService, PaymentRetryService, ReconciliationService, DashboardService, AuditService, DeterministicPaymentSimulator), `Mappings/MappingExtensions.cs`, `AuditActions` |
| `src/BankOps360.Infrastructure` | `Persistence/AppDbContext.cs`, `Persistence/DbSeeder.cs`, `Persistence/ConnectionStringHelper.cs`, `Migrations/`, Identity (`CurrentUser`, `AuthenticationService`, `IdentityService`), `DependencyInjection.AddBankOps360(connectionString)` |
| `src/BankOps360.API` | `Program.cs`, controllers, `Middleware/ExceptionHandlingMiddleware.cs`, `Middleware/CsrfValidationMiddleware.cs`, `Swagger/SwaggerExamplesSchemaFilter.cs`, `appsettings*.json` |
| `tests/BankOps360.UnitTests` | Domain rules, validators and application services against SQLite in-memory |
| `tests/BankOps360.IntegrationTests` | HTTP-level tests with `WebApplicationFactory<Program>` and SQLite in-memory (`BankOpsFactory`) |

## 2. Request lifecycle

```mermaid
sequenceDiagram
    autonumber
    participant B as Browser (Angular)
    participant FX as ForwardedHeaders + ExceptionHandling + Serilog
    participant CORS as CORS + RateLimiter
    participant A as Authentication + Authorization
    participant CSRF as CsrfValidationMiddleware
    participant C as Controller
    participant S as Application service
    participant DB as EF Core / PostgreSQL

    B->>FX: HTTP request (cookie bankops360.auth, X-XSRF-TOKEN for writes)
    FX->>CORS: Set original scheme/IP from proxy headers
    CORS->>A: Origin check, per-IP rate limit
    A->>CSRF: Identity cookie -> ClaimsPrincipal; [Authorize(Roles=...)]
    CSRF->>C: Antiforgery check for unsafe methods except /auth/login and /auth/csrf
    C->>C: Model binding + DataAnnotations
    C->>S: Validate with FluentValidation (ValidateRequestAsync), then call service
    S->>DB: Read/write entities, add AuditLog, save in a transaction
    S-->>C: DTO
    C-->>B: JSON (camelCase, string enums) or ProblemDetails on error
```

Pipeline order in `Program.cs`: forwarded headers → exception middleware → Serilog request logging → Swagger → HTTPS redirection (Production only) → routing → CORS (`Frontend` policy) → rate limiter → authentication → authorization → CSRF middleware → controllers → `/health` (minimal endpoint, anonymous).

Error responses follow RFC 7807. The exception middleware maps domain exceptions:

| Exception | HTTP status |
| --- | --- |
| FluentValidation / model-state failure | 400 with `errors` dictionary and joined `detail` |
| `UnauthenticatedException` | 401 |
| `ForbiddenOperationException` | 403 |
| `NotFoundException` | 404 |
| `ConflictException`, `InvalidStateTransitionException`, retry limit reached, duplicate user | 409 |
| Any other exception | 500 (generic message, details logged) |

## 3. Authentication and authorisation

- **Identity:** users are `ApplicationUser : IdentityUser` with `FullName` and `CreatedAtUtc`; roles are the Identity roles `Administrator`, `OperationsAnalyst`, `Auditor`. Each demo user has exactly one role.
- **Cookie:** `bankops360.auth`, `HttpOnly`, 8 hours sliding. Login/access-denied events return status codes instead of redirects.
- **CSRF:** `AddAntiforgery` with header `X-XSRF-TOKEN` and cookie `XSRF-TOKEN` (`HttpOnly=false`). `GET /api/v1/auth/csrf` issues the cookie. `CsrfValidationMiddleware` validates unsafe methods for authenticated users, skipping `/api/v1/auth/login` and `/api/v1/auth/csrf`; anonymous requests and safe methods pass through.
- **Role rules in controllers:**

| Controller | Class-level rule | Method-level overrides |
| --- | --- | --- |
| `AuthController` | `[Authorize]` | `login`, `csrf` are `[AllowAnonymous]`; login has rate limit `auth` |
| `DashboardController` | Administrator, OperationsAnalyst, Auditor | — |
| `TransactionsController` | Any authenticated user | `retry` requires Administrator or OperationsAnalyst and rate limit `sensitive`; payment retries list allows any authenticated user |
| `ExceptionsController` | Any authenticated user reads | create, assign, status, severity, notes, resolve require Administrator or OperationsAnalyst |
| `ReconciliationController` | Any authenticated user reads and sample file | `import` and `resolve` require Administrator or OperationsAnalyst; `import` has rate limit `sensitive` |
| `AuditController` | Administrator, Auditor | read-only endpoints only |
| `UsersController` | Administrator | `GET /users/analysts` allows Administrator and OperationsAnalyst |

- **Sensitive limits:** retry (`POST /transactions/{id}/retry`) and CSV import (`POST /reconciliation/import`) use the `sensitive` policy (60/minute per IP).
- **CORS:** origins come from configuration `FRONTEND_URL` (comma separated fallback `Cors:AllowedOrigins`, default `http://localhost:4200`); credentials are allowed.
- **Production cookies:** `ASPNETCORE_ENVIRONMENT=Production` defaults to `SameSite=None`, `Secure=Always` unless `CookieSettings__SameSite` / `CookieSettings__Secure` override them.

## 4. Startup behaviour

`Program.cs` reads configuration:

| Key / env var | Default | Meaning |
| --- | --- | --- |
| `ConnectionStrings:DefaultConnection` / `ConnectionStrings__DefaultConnection` | none (required) | PostgreSQL connection string. `postgres://` URLs are normalised by `ConnectionStringHelper.Normalize`. |
| `Database:Provider` / `Database__Provider` | `Postgres` | `Sqlite` only for tests. |
| `Database:ApplyMigrationsOnStartup` | `true` | Runs `db.Database.MigrateAsync()` at startup. |
| `Database:EnsureCreated` | `false` | Test-only `EnsureCreatedAsync()`. |
| `SeedDemoData` | `true` | Runs `DbSeeder.SeedAsync`. Idempotent. |
| `FRONTEND_URL` | `http://localhost:4200` | Allowed CORS origins. |
| `CookieSettings:SameSite` | Production `None`, else `Lax` | Cookie and antiforgery SameSite. |
| `CookieSettings:Secure` | Production `Always`, else `SameAsRequest` | Cookie Secure policy. |
| `DemoUsers:AdminPassword` etc. | empty → demo defaults | Override demo account passwords. |

If transactions already exist, the seeder does not add operational data again. It always ensures the demo users exist and applies the configured/default passwords only when a demo user is created (or the configured password is not blank). See [DATABASE.md](DATABASE.md).

## 5. Application services

| Service | Responsibility |
| --- | --- |
| `TransactionService` | Paged/filtered/sorted transaction list; detail with history, linked exceptions, retry attempts, retry eligibility and remaining attempts. Uses `(double)t.Amount` for amount sorting so the query works on SQLite and PostgreSQL. |
| `ExceptionManagementService` | Create (auto code `EXC-{year}-{seq:D4}`), assign to an analyst (must hold the OperationsAnalyst role), priority change, status change guarded by `ExceptionPolicy`, notes, resolve (requires reason + notes, auto-sets Resolved and resolvedAtUtc), history from audit logs. Auto-creates an exception for a failed payment when one is not already open. |
| `PaymentRetryService` | Validates eligibility (Failed, fewer than 3 attempts), enforces idempotency per `(TransactionId, IdempotencyKey)`, runs the deterministic simulator, records `PaymentRetryAttempt`, updates status/history, closes open exceptions on success, opens an exception on failure, writes audit rows, all in a transaction. Replaying the same key returns the original result with `idempotentReplay = true`. |
| `ReconciliationService` | Parses and validates CSV rows, stores `SettlementRecord`s with an `ImportBatchId`, matches them to transactions, classifies results, creates `MissingSettlementRecord` results, supports manual resolution, generates the sample CSV. |
| `DashboardService` | Aggregates summary metrics, daily trends (default 14 days), exception breakdowns and recent audit activity from the database. Aggregates in memory after loading the needed projection to stay provider-neutral. |
| `AuditService` | Append-only search with filters (`search`, `entityType`, `action`, `from`, `to`), paging and newest-first order. |
| `DeterministicPaymentSimulator` | Pure function: `(failureReason category, attemptNumber) → success or failure with message`. |

The `AppDbContext.SaveChangesAsync` override rejects modifications and deletions of `AuditLog` rows.

## 6. Validation

FluentValidation rules in `Validators/RequestValidators.cs` run through the `ValidateRequestAsync` extension before the service executes. Examples: login requires a valid email and password; create exception requires a transaction, a valid category/severity and a description (max lengths); notes and resolution notes are required with length limits; create user requires email, full name, a password that meets Identity policy (10+ characters with upper, lower, digit and symbol) and a valid role. Failures return 400 with a ProblemDetails body.

## 7. Swagger and health

- Swagger UI at `/swagger`, JSON at `/swagger/v1/swagger.json`. It includes XML documentation comments and cookie-auth security definition. A schema filter (`SwaggerExamplesSchemaFilter`) adds example payloads for common DTOs and requests.
- `GET /health` checks `db.Database.CanConnectAsync()` and returns `200` with `{ status, database, timestampUtc }` or `503`. It is anonymous and used by Render health checks.

## 8. Running and testing

```bash
cd backend
dotnet restore BankOps360.sln
dotnet run --project src/BankOps360.API          # uses launchSettings profile "http" -> http://localhost:5000
dotnet test BankOps360.sln                       # 62 unit + 11 integration tests
```

Migrations are managed with the local tool manifest (`.config/dotnet-tools.json`, dotnet-ef 8.0.11):

```bash
cd backend
dotnet tool restore
dotnet ef migrations add <Name> --project src/BankOps360.Infrastructure --startup-project src/BankOps360.API
```

## 9. Configuration for tests

`tests/BankOps360.IntegrationTests/BankOpsFactory.cs` replaces the production DbContext registration with SQLite in-memory (`Database:Provider=Sqlite`, `Database:EnsureCreated=true`, `Database:ApplyMigrationsOnStartup=false`), keeps seeding on, and hosts the real pipeline (auth, CSRF, controllers) through `WebApplicationFactory<Program>`. Details in [TESTING.md](TESTING.md).
