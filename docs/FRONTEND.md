# Frontend

The frontend is an **Angular 15.2.10** single-page application in `frontend/`, written in TypeScript 4.9.5 with RxJS 7.8.1, NgRx 15.4.0 and Angular Material 15.2.9. Unit tests use Jasmine and Karma.

## 1. Folder layout

```text
frontend/src/
├── environments/
│   ├── environment.ts            # development: apiUrl = http://localhost:5000/api/v1
│   └── environment.prod.ts       # production: apiUrl placeholder for Render
├── index.html
├── main.ts
├── styles.scss                   # Material theme + global design system (buttons, cards, tables, forms)
└── app/
    ├── app.module.ts             # root store, effects, interceptors, APP_INITIALIZER
    ├── app-routing.module.ts     # lazy routes; LayoutComponent shell guarded by AuthGuard
    ├── core/
    │   ├── guards/auth.guard.ts          # AuthGuard, RoleGuard
    │   ├── interceptors/                 # credentials.interceptor.ts, error.interceptor.ts
    │   ├── layout/                       # sidebar + top bar shell, role-filtered navigation
    │   ├── models/models.ts              # typed DTOs, enums, constants matching the API
    │   ├── services/                     # api-services.ts, notification.service.ts, http-params.util.ts
    │   └── utils/format.ts               # enumLabel, extractErrorMessage, newIdempotencyKey
    ├── shared/
    │   ├── shared.module.ts
    │   ├── components/                   # page-header, stat-card, badges, empty-state, pagination,
    │   │                                 # search-input, confirm-dialog, timelines, charts (SVG)
    │   ├── pipes/money.pipe.ts
    │   └── validators/form-validators.ts # noWhitespaceValidator, trimmedMinLength, strongPasswordValidator
    ├── store/
    │   ├── app/                          # UI state (sidebar) + AppState shape
    │   ├── auth/                         # actions, reducer, effects, selectors (re-exported in auth.selectors.ts)
    │   ├── dashboard/                    # actions, reducer, effects, selectors
    │   ├── transactions/                 # actions, reducer, effects, selectors
    │   └── exceptions/                   # actions, reducer, effects, selectors
    └── features/
        ├── auth/login/
        ├── dashboard/
        ├── transactions/transaction-list/, transaction-detail/
        ├── exceptions/exception-list/, exception-detail/, exception-create-dialog/
        ├── payment-retries/
        ├── reconciliation/               # list + upload + detail/resolve dialogs
        ├── audit-trail/                  # list + detail dialog
        └── user-management/              # user list, create form, role change
```

Every feature is a lazy-loaded Angular module. Route paths: `/login`, `/dashboard`, `/transactions`, `/transactions/:id`, `/exceptions`, `/exceptions/:id`, `/payment-retries` (Administrator, OperationsAnalyst), `/reconciliation`, `/audit` (Administrator, Auditor), `/users` (Administrator).

## 2. NgRx state design

```mermaid
flowchart TD
    subgraph Root["StoreModule.forRoot (app.module.ts)"]
        APP["app<br/>sidebarCollapsed"]
        AUTH["auth<br/>user, loading, error, initialized"]
    end

    subgraph Feature["forFeature (lazy modules)"]
        DASH["dashboard<br/>summary, trends, breakdown, activities<br/>+ loading/error per section"]
        TX["transactions<br/>items, totalCount, query, detail<br/>retrying, retryError"]
        EX["exceptions<br/>items, totalCount, query, detail<br/>saving, actionError"]
    end

    UI["Components"] -->|"dispatch actions"| EFFECTS["Effects<br/>AuthEffects, DashboardEffects,<br/>TransactionsEffects, ExceptionsEffects"]
    EFFECTS -->|"HTTP via services"| API["REST API"]
    API -->|"success / failure actions"| REDUCERS["Reducers"]
    REDUCERS --> STATE["State slices"]
    STATE -->|"selectors + async pipe"| UI
    EFFECTS -->|"side effects: notifications, navigation"| UI
```

### `auth`
- Actions: `login`, `loginSuccess`, `loginFailure`, `sessionLoaded`, `logout`, `logoutSuccess`.
- Effects: calls `POST /auth/login`, navigates to `/dashboard` on success; calls `POST /auth/logout` and clears state even if the API call fails; redirects to `/login` on `logoutSuccess`.
- Selectors: `selectUser`, `selectIsAuthenticated`, `selectRoles`, `selectCanOperate` (Administrator or OperationsAnalyst), `selectIsAdmin`, `selectIsAuditorOnly`, `selectHasRole(roles)`.
- `APP_INITIALIZER` (`initializeSession`) fetches the CSRF token then `GET /auth/me` and dispatches `sessionLoaded`.

### `dashboard`
- `loadDashboard` fans out to four effects: summary, transaction trends (14 days), exception breakdown, recent activities.
- Each section tracks its own loading state and error message so one slow section does not block the others.
- All numbers come from the API; the component only formats them (`MoneyPipe`, percent, date) and builds SVG chart series.

### `transactions`
- `query` (`page`, `pageSize`, `search`, `status`, `paymentType`, `currency`, `dateFrom`, `dateTo`, `sortBy`, `sortOrder`) is server-side: the `queryChanged$` effect maps `setTransactionQuery` to `loadTransactions`, and `loadTransactions$` sends the current query to `GET /transactions`.
- Deep links such as `/transactions?status=Failed` are read once from `queryParamMap` and applied to the query.
- Detail state: `detail`, `detailLoading`, `detailError`; retry state: `retrying`, `retryError`. A successful retry triggers a success action; the effect shows a snackbar and reloads both the detail and the list.

### `exceptions`
- List state mirrors transactions (query + items + total + loading/error).
- Mutations (`createException`, `assignException`, `updateExceptionStatus`, `updateExceptionSeverity`, `addExceptionNote`, `resolveException`) set `saving`, call the API, and on success emit `exceptionMutationSuccess`; the effect shows a message, navigates to the new exception when created, and reloads detail and list.
- `allowedNextStatuses` from `GET /exceptions/{id}` drives the status buttons. `Resolved` is only reachable through the resolve action (`POST /exceptions/{id}/resolve`).

### Components with local state
Payment retries, reconciliation, audit trail and user management call the API services directly and keep state in the component. They are mostly read views with a single action, so a store slice would add code without adding value.

## 3. HTTP, errors and guards

- `CredentialsInterceptor`: sets `withCredentials: true` on requests to `environment.apiUrl`.
- `HttpClientXsrfModule.withOptions({ cookieName: 'XSRF-TOKEN', headerName: 'X-XSRF-TOKEN' })` sends the antiforgery header on writes.
- `ErrorInterceptor`: described in [ARCHITECTURE.md](ARCHITECTURE.md#5-error-handling).
- `AuthGuard`: redirects anonymous users to `/login`.
- `RoleGuard`: reads `route.data.roles`; anonymous users go to `/login`, signed-in users without a required role are redirected to `/dashboard`. The sidebar filters navigation items with the same role list. Hiding a button is a convenience only — the API returns `403` if the role is missing.

## 4. UI and design system

Global styles in `src/styles.scss` provide layout and reusable classes: `.page`, `.card`, `.btn` (`.btn--primary`, `.btn--ghost`, `.btn--sm`), `.notice` (`--info`, `--error`, `--success`, `--warning`), `.toolbar`, `.field`, `.data-table`, `.table-scroll`, `.stat-grid`, `.grid-2`, `.grid-2-1`, `.detail-grid`, `.badge*`, `.severity*`, `.link-btn`. Angular Material is used for icons, dialogs, snackbars and the theme palette (`mat-icon`, `MatDialog`, `MatSnackBar`).

Reusable components: `app-page-header`, `app-stat-card`, `app-status-badge` (payment, exception, reconciliation, retry), `app-severity-badge`, `app-loading-indicator`, `app-empty-state`, `app-pagination`, `app-search-input` (debounced), `app-confirm-dialog`, `app-transaction-timeline`, `app-audit-timeline`, `app-line-chart`, `app-donut-chart`.

Charts are dependency-free SVG components that accept plain point/segment arrays; they scale to their container and include accessible labels.

Role-based UI behaviour:
- **Auditor:** no "Open exception", retry, import, resolve or workflow buttons; read-only notices on exception and reconciliation views; navigation shows Audit trail but hides Payment retries and User management.
- **OperationsAnalyst:** all operational actions; no Audit trail or User management navigation.
- **Administrator:** everything, including User management.

## 5. Environment configuration

- `src/environments/environment.ts` → `apiUrl: 'http://localhost:5000/api/v1'`.
- `src/environments/environment.prod.ts` → `apiUrl: 'https://YOUR-BACKEND.onrender.com/api/v1'` (placeholder; replace with your Render service URL before the Vercel build). `angular.json` swaps this file in the production configuration.
- `npm start` runs `ng serve --host 127.0.0.1 --port 4200`. No dev proxy is needed because the API enables CORS for `http://localhost:4200`.

## 6. Tests

Specs live next to the code (`*.spec.ts`): reducers and selectors (`auth`, `dashboard`, `transactions`, `exceptions`), effects with `provideMockActions` + `HttpClientTestingModule`, guards, interceptors, API services, validators/format helpers, badge components, `DashboardComponent`, `TransactionListComponent` and `ExceptionListComponent`. See [TESTING.md](TESTING.md) for the current count and results.

## 7. Build notes

- `npx ng build --configuration production` emits `dist/frontend` with hashed bundles, one lazy chunk per feature module, and budgets of 2 MB (initial warning) / 4 MB (error). Last measured initial total: about 850 kB raw (about 192 kB transfer).
- `frontend/vercel.json` sets build command `npm run build`, output `dist/frontend`, and rewrites all routes to `/index.html` for SPA deep links.
- On Windows the production build took about 105 seconds on the test machine; this is normal for Angular 15 with esbuild disabled.
