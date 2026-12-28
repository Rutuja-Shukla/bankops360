# BankOps 360 — Frontend

Angular 15.2.10 single-page application for BankOps 360. It uses TypeScript 4.9.5, RxJS 7.8.1, NgRx 15.4.0, Angular Material 15.2.9 and a small SCSS design system. Tests use Jasmine and Karma.

> Demonstration project: all data is synthetic and payment processing is simulated.

Full project documentation is in the repository root: [README.md](../README.md) and [docs/](../docs/).

## Run locally

```bash
npm install --legacy-peer-deps
npm start
```

Open `http://localhost:4200`. The app calls the API at `http://localhost:5000/api/v1` (see `src/environments/environment.ts`). Start the backend first (see the root README).

`@angular/cdk` and `@angular/material` are pinned to `15.2.9` because `15.2.10` was not published for those packages; `--legacy-peer-deps` is needed on newer npm versions.

## Build

```bash
npx ng build --configuration production
```

Output goes to `dist/frontend`. The production configuration swaps `environment.ts` for `environment.prod.ts`.

**Before deploying to Vercel**, set the API URL in `src/environments/environment.prod.ts`:

```ts
export const environment = {
  production: true,
  apiUrl: 'https://YOUR-BACKEND.onrender.com/api/v1'
};
```

`vercel.json` configures the build command (`npm run build`), output directory (`dist/frontend`) and SPA rewrites to `/index.html`.

## Tests

```bash
# Windows Git Bash
CHROME_BIN="/c/Program Files/Google/Chrome/Application/chrome.exe" npx ng test --watch=false --browsers=ChromeHeadless

# Linux CI (root)
npx ng test --watch=false --browsers=ChromeHeadlessNoSandbox
```

Last verified result: 84 specs, 84 passed.

## Structure

```text
src/app/
├── core/       models, API services, interceptors, guards, layout, helpers
├── shared/     SharedModule, reusable components, SVG charts, money pipe, validators
├── store/      NgRx: app UI, auth, dashboard, transactions, exceptions
└── features/   lazy-loaded pages: auth, dashboard, transactions, exceptions,
                payment-retries, reconciliation, audit-trail, user-management
```

Details: [docs/FRONTEND.md](../docs/FRONTEND.md).
