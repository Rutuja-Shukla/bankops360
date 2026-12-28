# Deployment

The intended free-tier deployment is:

- **Frontend (Angular SPA):** Vercel, built from `frontend/`, output `dist/frontend`, with SPA rewrites.
- **API (.NET 8):** Render Web Service built from `backend/Dockerfile`, health check `/health`.
- **Database:** PostgreSQL. Either the Render free PostgreSQL included in `render.yaml`, or an external PostgreSQL (Neon, Supabase, Aiven, …) connected with `ConnectionStrings__DefaultConnection`.

> These steps are documented from the project configuration. The deployment itself was **not executed** during verification (no Vercel or Render account was used, and Docker was not running).

## 1. Deployment diagram

```mermaid
flowchart TB
    Dev["Developer pushes to GitHub main"] --> GH["GitHub Actions CI<br/>backend-ci.yml, frontend-ci.yml"]
    Dev --> Vercel["Vercel<br/>Angular build + SPA rewrites"]
    Dev --> Render["Render<br/>Docker web service (free plan)"]
    Vercel -->|"HTTPS https://<app>.vercel.app"| Browser["User browser"]
    Browser -->|"HTTPS /api/v1<br/>cookie bankops360.auth<br/>SameSite=None; Secure"| Render
    Render -->|"Npgsql ConnectionStrings__DefaultConnection"| PG[("PostgreSQL<br/>Render free or external")]
    Render -->|"GET /health every check"| Render
    Vercel -.->|"must be listed in FRONTEND_URL on Render"| Render
```

## 2. Prepare the repository

```bash
git init
git add .
git commit -m "Initial commit: BankOps 360 portfolio project"
git branch -M main
git remote add origin https://github.com/<your-user>/bankops360.git
git push -u origin main
```

Before pushing, check that `.gitignore` excludes `node_modules/`, `dist/`, `bin/`, `obj/` and any `.env` file. Do not commit real secrets.

## 3. Database

### Option A — Render free PostgreSQL (included in `render.yaml`)
When you deploy the Blueprint, Render creates `bankops360-db` and injects its connection string into `ConnectionStrings__DefaultConnection` with `fromDatabase`. Limits: Render free PostgreSQL instances expire after about 30 days and have small storage/connection limits. When it expires, create a new database or switch to Option B.

### Option B — external PostgreSQL (recommended for a long-lived demo)
1. Create a database on your provider (Neon, Supabase, Aiven, Railway, etc.).
2. Copy the connection string. Both formats are accepted:
   - Npgsql: `Host=<host>;Port=5432;Database=<db>;Username=<user>;Password=<password>;SSL Mode=Require;Trust Server Certificate=true` (use the exact SSL options your provider requires)
   - URL: `postgres://user:password@host:5432/db?sslmode=require` (`ConnectionStringHelper.Normalize` converts it)
3. In Render, edit the web service environment and set `ConnectionStrings__DefaultConnection` to that value (or remove the `fromDatabase` block in `render.yaml` and set it in the dashboard).

The API applies EF Core migrations and seeds demo data at startup (`Database__ApplyMigrationsOnStartup=true`, `SeedDemoData=true`), so no manual database setup is needed.

## 4. Deploy the API on Render

### Option A — Blueprint (`render.yaml`)
1. Push the repository to GitHub.
2. Render Dashboard → **New +** → **Blueprint** → select the repository.
3. Render reads `render.yaml`, creates the free PostgreSQL database and the Docker web service `bankops360-api`, and asks for values for variables marked `sync: false`:
   - `FRONTEND_URL`: your Vercel URL, for example `https://bankops360.vercel.app`. You can set a temporary value and update it after the Vercel deploy (step 5).
   - `DemoUsers__AdminPassword`, `DemoUsers__AnalystPassword`, `DemoUsers__AuditorPassword`: optional. Leave empty to use the documented demo passwords; set strong values for a public demo.
4. Apply. Wait for the first deploy and for the health check `/health` to pass.

### Option B — manual Web Service
1. Render Dashboard → **New +** → **Web Service** → connect the repository.
2. Settings:
   - **Runtime:** Docker
   - **Dockerfile path:** `./backend/Dockerfile`
   - **Docker context:** `./backend`
   - **Health check path:** `/health`
   - **Region / plan:** free
3. Environment variables:
   | Key | Value |
   | --- | --- |
   | `ASPNETCORE_ENVIRONMENT` | `Production` |
   | `ConnectionStrings__DefaultConnection` | your PostgreSQL connection string |
   | `FRONTEND_URL` | `https://<your-app>.vercel.app` (comma separated if more than one) |
   | `CookieSettings__SameSite` | `None` |
   | `CookieSettings__Secure` | `Always` |
   | `Database__ApplyMigrationsOnStartup` | `true` |
   | `SeedDemoData` | `true` |
   | `DemoUsers__AdminPassword` | optional secret |
   | `DemoUsers__AnalystPassword` | optional secret |
   | `DemoUsers__AuditorPassword` | optional secret |
4. Create the service. The Dockerfile listens on `PORT` (default `10000`) and exposes `10000`.

Verify:
- `https://<service>.onrender.com/health` → `200` with `"status":"Healthy"`.
- `https://<service>.onrender.com/swagger` → Swagger UI.

**Dockerfile notes:** multi-stage build (SDK 8 build stage, ASP.NET 8 runtime stage), non-root `$APP_UID` user, `ASPNETCORE_URLS` built from `PORT` at start, `UseForwardedHeaders` enabled so `X-Forwarded-Proto` from Render is honoured.

## 5. Deploy the frontend on Vercel

1. Set the production API URL in `frontend/src/environments/environment.prod.ts`:
   ```ts
   export const environment = {
     production: true,
     apiUrl: 'https://YOUR-BACKEND.onrender.com/api/v1' // replace with your Render URL
   };
   ```
   Commit and push this change. (The committed value is a placeholder.)
2. Vercel Dashboard → **Add New…** → **Project** → import the GitHub repository.
3. Configure the project:
   - **Root Directory:** `frontend`
   - **Framework Preset:** Angular (or Other)
   - **Build Command:** `npm run build` (override if needed)
   - **Output Directory:** `dist/frontend`
   - **Install Command:** `npm install --legacy-peer-deps` (override the default; Angular 15 packages need legacy peer resolution on newer npm)
   - **Node.js Version:** 20.x (Project Settings → General)
4. Deploy. `frontend/vercel.json` already contains `{ "rewrites": [{ "source": "/(.*)", "destination": "/index.html" }] }`, so deep links such as `/exceptions/<id>` work on refresh.
5. Update the Render environment variable `FRONTEND_URL` to the Vercel production URL (and any preview URL you want to allow) and let Render redeploy or restart the service. CORS and cookie settings depend on this value.

Alternatively from the CLI: `cd frontend && npx vercel --prod` after `npx vercel login`; set the same root/build/output values when prompted.

## 6. Post-deployment checks

1. Open `https://<your-app>.vercel.app`, sign in with a demo account. If the API was asleep, the first request can take 30–60 seconds; the UI shows an availability message instead of failing silently.
2. Check DevTools → Application → Cookies: `bankops360.auth` and `XSRF-TOKEN` must be `Secure` and `SameSite=None` for the API domain.
3. Perform a write action (for example open an exception or retry a failed payment). Requests must include the `X-XSRF-TOKEN` header. A `403` here usually means the CSRF cookie/header pair was not sent (check CORS credentials and `FRONTEND_URL`).
4. Sign in as the Auditor: workflow buttons are hidden and `POST`/`PUT` calls return `403` (if attempted directly).
5. Check `https://<service>.onrender.com/health` returns `200`.
6. Try the sample CSV upload in Reconciliation as an analyst or admin.

## 7. Local Docker (optional)

```bash
docker compose up --build
```

Starts PostgreSQL 16 and the API on `http://localhost:5000` (container port `10000` mapped to host `5000`). Run the frontend with `cd frontend && npm start`. This was not verified here because the Docker daemon was not running.

## 8. Common issues

| Symptom | Likely cause | Fix |
| --- | --- | --- |
| Browser CORS error | `FRONTEND_URL` on Render does not match the Vercel origin (scheme and host must match exactly) | Set `FRONTEND_URL` to `https://<app>.vercel.app` and restart the service |
| `401` right after login in production | Cookies not sent cross-site | Confirm `ASPNETCORE_ENVIRONMENT=Production` or set `CookieSettings__SameSite=None` and `CookieSettings__Secure=Always` |
| `403` on writes | CSRF token/header missing | Ensure `GET /auth/csrf` succeeds and `X-XSRF-TOKEN` is sent; check the API is HTTPS so the Secure cookie is stored |
| First request slow or fails | Render free service is asleep | Wait and retry; the frontend treats status `0` as "API waking up" |
| `503` on `/health` | Database unreachable or expired free Render PostgreSQL | Check `ConnectionStrings__DefaultConnection`, replace expired database |
| Vercel build fails on peer dependencies | npm strict peer resolution | Set Install Command to `npm install --legacy-peer-deps` |
| 404 on refresh of `/transactions/<id>` | Rewrites missing | Confirm `frontend/vercel.json` is deployed with the project |
| Login always says invalid | Demo passwords overridden by env vars | Use the configured `DemoUsers__*Password` values |

## 9. Free-tier limitations

- Render free web services spin down after about 15 minutes without traffic and have 512 MB RAM / limited build minutes.
- Render free PostgreSQL expires after about 30 days.
- The API uses in-memory rate limiting (per instance) and default in-memory Identity data protection keys. Sessions may be invalidated when the container restarts or redeploys. This is acceptable for a demo, not for production.
- `Database:ApplyMigrationsOnStartup` and `SeedDemoData` run on each start; they are idempotent but assume a single instance.
- Vercel Hobby is for personal, non-commercial use with usage limits.
