# BankOps 360

BankOps 360 is a portfolio project that demonstrates a **banking payment operations and exception management platform**. It combines an Angular 15 back-office single-page application with a .NET 8 REST API and a PostgreSQL database.

> **Demonstration only.** All customers, accounts, payments, settlement records and users are synthetic. Payment processing and payment retries are **simulated** in code. There is no connection to a real bank, payment scheme, card processor or core banking system. Do not use this project with real financial data.

## What you can do in the app

| Module | What it shows |
| --- | --- |
| **Dashboard** | Payment counts and value, success rate, open/resolved exceptions, reconciliation summary, 14-day trends, status distribution, exception breakdown and latest audit activity. Every number is aggregated from the database by the API. |
| **Transactions** | Server-side search, filter (status, type, currency, date range), sorting, pagination and a detail view with status history timeline, linked exceptions, retry attempts and a simulated retry action. |
| **Exceptions** | Create an exception, assign it to an analyst, change priority, move it through a guarded status workflow, add investigation notes, resolve or reject it, and view its history. Opening or retrying a failed payment can also create an exception automatically. |
| **Payment retries** | Retry eligible failed payments (maximum 3 attempts) through a deterministic **simulated** processor, with an `Idempotency-Key`, audit entries and no duplicate payment records. |
| **Reconciliation** | Upload a settlement CSV file, validate it, match settlement records against internal payments, classify mismatches (amount mismatch, missing internal transaction, missing settlement record, duplicate / pending review), and resolve discrepancies manually. A sample file can be downloaded from the UI or the API. |
| **Audit trail** | Read-only, append-only history of logins, status changes, exception workflow steps, retries, settlement imports and resolutions. Search and filter by entity, action and date. |
| **Users & roles** | Administrators create users and change roles. Three roles: **Administrator**, **OperationsAnalyst**, **Auditor**. The API enforces every permission with role-based authorisation; the UI hides actions the signed-in user cannot use. |

Screenshots are not included yet. See [screenshots/README.md](screenshots/README.md) for the list of screens to capture.

## Technology stack

| Layer | Technology |
| --- | --- |
| Frontend | Angular 15.2.10, TypeScript 4.9.5, RxJS 7.8.1, NgRx 15.4.0 (Store, Effects, Selectors, DevTools), Angular Material 15.2.9 + CDK, SCSS design system, Jasmine + Karma |
| Backend | C# / ASP.NET Core Web API on .NET 8 (`net8.0`), Entity Framework Core 8.0.11, Npgsql 8.0.11, ASP.NET Core Identity (cookie auth), FluentValidation 11.9.2, Serilog 8.0.3, Swashbuckle 6.6.2, rate limiting |
| Database | PostgreSQL (production and local development); SQLite in-memory for automated tests |
| Tests | xUnit 2.6.6 (unit + integration with `WebApplicationFactory`), Jasmine/Karma |
| Deployment | Vercel (static Angular SPA + rewrites), Render (Docker web service from `backend/Dockerfile`, optional Render PostgreSQL), GitHub Actions CI |

## Repository structure

```text
.
├── .env.example                    # Example environment variables (copy to .env for compose)
├── .gitignore
├── docker-compose.yml              # Local PostgreSQL 16 + API container
├── render.yaml                     # Render Blueprint: Docker API + optional PostgreSQL
├── sample-data/
│   └── settlement-records.csv      # Sample settlement CSV for reconciliation uploads
├── screenshots/
│   └── README.md                   # Placeholder for screenshots
├── docs/
│   ├── ARCHITECTURE.md             # System design, diagrams, layers, security model
│   ├── FRONTEND.md                 # Angular structure, NgRx state, components
│   ├── BACKEND.md                  # API layers, request pipeline, auth, CSRF
│   ├── DATABASE.md                 # ER diagram, tables, indexes, seeding
│   ├── API_REFERENCE.md            # Every endpoint with request and response details
│   ├── BUSINESS_WORKFLOWS.md       # Exception, retry and reconciliation workflows
│   ├── TESTING.md                  # Test strategy, commands, verified results
│   ├── DEPLOYMENT.md               # Vercel + Render + Docker + CI/CD
│   ├── INTERVIEW_GUIDE.md          # Talking points and likely interview questions
│   └── DEVELOPMENT_DECISIONS.md    # Decisions, trade-offs and known limits
├── .github/workflows/
│   ├── frontend-ci.yml             # Build + Karma tests
│   └── backend-ci.yml              # Restore + build + xUnit tests
├── backend/
│   ├── BankOps360.sln
│   ├── Dockerfile
│   ├── .dockerignore
│   ├── .config/dotnet-tools.json   # dotnet-ef 8.0.11 local tool
│   ├── src/
│   │   ├── BankOps360.Domain/         # Entities, enums, domain rules, domain exceptions
│   │   ├── BankOps360.Application/    # DTOs, validators, interfaces, services, mapping
│   │   ├── BankOps360.Infrastructure/ # EF Core DbContext, migrations, Identity, seeder
│   │   └── BankOps360.API/            # Controllers, middleware, Swagger, Program.cs
│   └── tests/
│       ├── BankOps360.UnitTests/        # Domain rules + application service tests (62)
│       └── BankOps360.IntegrationTests/ # API tests with SQLite in-memory (11)
└── frontend/
    ├── package.json
    ├── angular.json
    ├── karma.conf.js
    ├── vercel.json                 # Vercel build + SPA rewrites
    ├── README.md
    └── src/
        ├── environments/           # environment.ts (local), environment.prod.ts (placeholder API URL)
        └── app/
            ├── core/               # Models, services, interceptors, guards, layout
            ├── shared/             # Shared module, components, pipes, validators
            ├── store/              # NgRx: app UI, auth, dashboard, transactions, exceptions
            └── features/           # Lazy-loaded pages: auth, dashboard, transactions,
                                    # exceptions, payment-retries, reconciliation,
                                    # audit-trail, user-management
```

## Getting started (local)

Prerequisites: .NET 8 SDK, Node.js 18 or 20 (developed and tested with Node 22), PostgreSQL 16 (or Docker Desktop for `docker compose`).

### 1. Start PostgreSQL

Option A – Docker (recommended if Docker is running):

```bash
docker compose up -d postgres
```

Option B – your own local PostgreSQL: create database `bankops360` and user `bankops360` with password `bankops360_local_dev` (or set your own connection string).

### 2. Run the API

```bash
cd backend
dotnet restore BankOps360.sln
dotnet run --project src/BankOps360.API
```

- API base URL: `http://localhost:5000/api/v1`
- Swagger UI: `http://localhost:5000/swagger`
- Health check: `http://localhost:5000/health`
- On startup the API applies EF Core migrations (unless disabled) and seeds synthetic demo data. Both steps are idempotent.
- Development connection string (from `appsettings.Development.json`): `Host=localhost;Port=5432;Database=bankops360;Username=bankops360;Password=bankops360_local_dev`. Override it with the `ConnectionStrings__DefaultConnection` environment variable.

### 3. Run the frontend

```bash
cd frontend
npm install --legacy-peer-deps
npm start
```

Open `http://localhost:4200`. The frontend calls `http://localhost:5000/api/v1` (see `frontend/src/environments/environment.ts`), so CORS on the API allows `http://localhost:4200` (`FRONTEND_URL`).

## Demo accounts

Passwords below are **demo defaults only** and are documented on purpose so anyone can try the app. Override them with `DemoUsers__AdminPassword`, `DemoUsers__AnalystPassword`, `DemoUsers__AuditorPassword` before any public deployment.

| Role | Name | Email | Password | Can do |
| --- | --- | --- | --- | --- |
| Administrator | Aarav Mehta | `admin@bankops360.demo` | `Admin#2026` | Everything, including user management and role changes |
| Operations Analyst | Priya Sharma | `analyst@bankops360.demo` | `Analyst#2026` | Transactions, exceptions, retries, reconciliation imports and resolutions |
| Operations Analyst | Daniel Okafor | `analyst2@bankops360.demo` | `Analyst#2026` | Same as Operations Analyst (second analyst for assignment) |
| Auditor | Sofia Alvarez | `auditor@bankops360.demo` | `Auditor#2026` | Read-only access to operational data and the audit trail |

What each role can call on the API:

| Capability | Administrator | OperationsAnalyst | Auditor |
| --- | :---: | :---: | :---: |
| Dashboard, transactions, exceptions, reconciliation, payment retries views | Yes | Yes | Yes |
| Create/update exceptions, notes, assignments, resolutions | Yes | Yes | No (403) |
| Retry a failed payment | Yes | Yes | No (403) |
| Import settlement CSV, resolve reconciliation discrepancy | Yes | Yes | No (403) |
| Audit trail (`/api/v1/audit`) | Yes | No (403) | Yes |
| Payment retries list (`/api/v1/payment-retries`) | Yes | Yes | Yes |
| User management (`/api/v1/users`) | Yes | No (403) | No (403) |
| Analyst list (`/api/v1/users/analysts`) | Yes | Yes | No (403) |

## Tests and builds

All commands below were run in this workspace during the last verification pass. See [docs/TESTING.md](docs/TESTING.md) for the full report, including what was **not** verified.

```bash
# Backend (from backend/)
dotnet build BankOps360.sln
dotnet test BankOps360.sln
# Result: UnitTests 62 passed, IntegrationTests 11 passed, 0 failed.

# Frontend production build (from frontend/)
npx ng build --configuration production
# Result: build succeeded (main bundle about 703 kB raw / 169 kB estimated transfer).

# Frontend unit tests (from frontend/)
npx ng test --watch=false --browsers=ChromeHeadless
# Result: 84 specs, 84 passed.
```

On Linux CI and on machines where Chrome must run as root, use `--browsers=ChromeHeadlessNoSandbox` (configured in `frontend/karma.conf.js`).

## Deployment (summary)

The exact steps are in [docs/DEPLOYMENT.md](docs/DEPLOYMENT.md).

1. **Database:** create a PostgreSQL database (Render free PostgreSQL from `render.yaml`, or an external provider such as Neon) and get its connection string.
2. **Backend on Render:** create a Docker web service from `backend/Dockerfile`, health check `/health`, and set `ConnectionStrings__DefaultConnection`, `FRONTEND_URL`, `CookieSettings__SameSite=None`, `CookieSettings__Secure=Always`, and optional `DemoUsers__*Password` secrets. Or use the included `render.yaml` Blueprint.
3. **Frontend on Vercel:** import the repository, root directory `frontend`, build command `npm run build`, output directory `dist/frontend`. Set `apiUrl` in `frontend/src/environments/environment.prod.ts` to `https://YOUR-BACKEND.onrender.com/api/v1` (a placeholder is committed), then redeploy. SPA rewrites are in `frontend/vercel.json`.
4. **CORS/cookies:** set `FRONTEND_URL` on Render to the Vercel URL. In Production the API uses `SameSite=None; Secure` cookies and antiforgery cookie `XSRF-TOKEN`, validated through the `X-XSRF-TOKEN` header.

Environment variables are listed in [.env.example](.env.example).

## Free-tier limitations to expect

- **Render free web service** spins down after about 15 minutes without traffic. The next request (and the first login) can take 30–60 seconds while the container starts. The frontend shows a message when the API cannot be reached.
- **Render free PostgreSQL** expires after about 30 days. For a long-lived demo, use an external PostgreSQL and change `ConnectionStrings__DefaultConnection`. Both `postgres://...` URLs and Npgsql `Host=...;` strings are accepted.
- **Rate limiting** is in-memory per instance (login: 20 requests/minute per IP; retries and CSV imports: 60 requests/minute per IP). It resets on restart and does not coordinate across instances.
- **In-memory ASP.NET Core Identity data protection keys** are not shared across instances or persisted by default. On a single free instance this is fine; sessions can be invalidated when the container restarts.
- **Vercel** free hobby deployment is intended for personal/demo use; builds and functions have usage limits.
- The app applies migrations and seeds on every startup; the seeder skips operational data when transactions already exist.

## Documentation

- [Architecture](docs/ARCHITECTURE.md)
- [Frontend](docs/FRONTEND.md)
- [Backend](docs/BACKEND.md)
- [Database](docs/DATABASE.md)
- [API reference](docs/API_REFERENCE.md)
- [Business workflows](docs/BUSINESS_WORKFLOWS.md)
- [Testing](docs/TESTING.md)
- [Deployment](docs/DEPLOYMENT.md)
- [Interview guide](docs/INTERVIEW_GUIDE.md)
- [Development decisions](docs/DEVELOPMENT_DECISIONS.md)
