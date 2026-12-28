# API Reference

Base URL: `{host}/api/v1` (local: `http://localhost:5000/api/v1`; Swagger UI: `/swagger`; health: `/health`).

Conventions:
- JSON bodies use **camelCase**. Enums are **strings** in the exact casing listed below.
- Paged responses have the shape `{ "items": [...], "page": 1, "pageSize": 20, "totalCount": 0, "totalPages": 0 }`. `page` starts at 1; `pageSize` default 20 (maximum 100, values above are clamped).
- Errors use `application/problem+json` (RFC 7807): `{ "type", "title", "status", "detail", "errors"?, "traceId" }`.
- Authentication: cookie `bankops360.auth` from login. Unsafe methods (`POST`, `PUT`, `PATCH`, `DELETE`) from an authenticated caller must also send `X-XSRF-TOKEN`, copied from the `XSRF-TOKEN` cookie returned by `GET /auth/csrf`.
- Roles: `Administrator` (Admin), `OperationsAnalyst` (Analyst), `Auditor`. "Ops" below means Admin or Analyst.

## Roles at a glance

| Endpoint group | Anonymous | Analyst | Admin | Auditor |
| --- | :---: | :---: | :---: | :---: |
| `auth/login`, `auth/csrf`, `health` | Yes | Yes | Yes | Yes |
| `auth/me`, `auth/logout` | No | Yes | Yes | Yes |
| `dashboard/*` | No | Yes | Yes | Yes |
| `transactions` reads | No | Yes | Yes | Yes |
| `transactions/{id}/retry` | No | Yes | Yes | No |
| `payment-retries` | No | Yes | Yes | Yes |
| `exceptions` reads | No | Yes | Yes | Yes |
| `exceptions` create/assign/status/severity/notes/resolve | No | Yes | Yes | No |
| `reconciliation` reads + sample-file | No | Yes | Yes | Yes |
| `reconciliation/import`, `reconciliation/{id}/resolve` | No | Yes | Yes | No |
| `audit` | No | No | Yes | Yes |
| `users` (list/create/role) | No | No | Yes | No |
| `users/analysts` | No | Yes | Yes | No |

## Auth

### `GET /auth/csrf` — anonymous
Issues the antiforgery cookie `XSRF-TOKEN` and returns `{ "token": "..." }`. Call before the first write. The Angular app calls this at startup.

### `POST /auth/login` — anonymous, rate limit `auth` (20/min per IP)
Request:
```json
{ "email": "analyst@bankops360.demo", "password": "Analyst#2026" }
```
Response `200`:
```json
{ "id": "…", "email": "analyst@bankops360.demo", "fullName": "Priya Sharma", "roles": ["OperationsAnalyst"] }
```
Sets the `bankops360.auth` cookie. Invalid credentials → `401`; validation → `400`; too many attempts → `429`.

### `POST /auth/logout` — authenticated
Signs out and clears the cookie. Response `204`. Requires the antiforgery header.

### `GET /auth/me` — authenticated
Returns `UserInfo` (`id`, `email`, `fullName`, `roles`) for the cookie session, or `401` when not signed in.

## Dashboard — any authenticated role

### `GET /dashboard/summary`
Returns totals computed from the database:
```json
{
  "totalTransactions": 120,
  "totalTransactionValue": 512340.50,
  "completedTransactions": 60,
  "pendingTransactions": 12,
  "failedTransactions": 24,
  "underReviewTransactions": 12,
  "reversedTransactions": 12,
  "openExceptions": 28,
  "resolvedExceptions": 13,
  "reconciliationDiscrepancies": 8,
  "unresolvedReconciliationDiscrepancies": 5,
  "paymentSuccessRate": 50.0,
  "generatedAtUtc": "2026-12-28T10:00:00Z",
  "recentFailedPayments": [{ "id": "…", "transactionId": "TXN-…", "referenceNumber": "PAY-…", "paymentType": "DomesticTransfer", "amount": 1250.50, "currency": "USD", "failureReason": "Insufficient funds in source account", "transactionDateUtc": "…" }],
  "highPriorityExceptions": [{ "id": "…", "exceptionCode": "EXC-2026-0001", "transactionReference": "PAY-…", "category": "ComplianceReview", "severity": "Critical", "status": "Open", "assignedAnalystName": null, "createdAtUtc": "…" }],
  "reconciliation": { "totalResults": 20, "matched": 10, "amountMismatch": 3, "missingInternalTransaction": 2, "missingSettlementRecord": 3, "pendingReview": 2, "resolved": 3 }
}
```
(The numbers above illustrate the shape; the real values are aggregated from the current data.)

### `GET /dashboard/transaction-trends?days=14`
`days` is optional (default 14, 1–90). Returns `{ "daily": [{ "date", "transactionCount", "totalValue", "completedCount", "failedCount", "pendingCount" }], "statusDistribution": [{ "label", "count", "totalValue" }] }`.

### `GET /dashboard/exception-breakdown`
Returns `{ "byCategory": [{ "category", "total", "open", "resolved" }], "bySeverity": [{ "severity", "open" }], "byStatus": [{ "status", "count" }] }`.

### `GET /dashboard/recent-activities?count=8`
`count` optional (default 10, 1–50). Returns an array of audit log entries (newest first).

## Transactions

### `GET /transactions` — any authenticated role
Query parameters:

| Parameter | Type | Notes |
| --- | --- | --- |
| `page`, `pageSize` | int | Default 1 / 20; pageSize max 100 |
| `search` | string | Matches transaction ID, reference number or customer reference |
| `status` | enum | `Completed`, `Pending`, `Failed`, `UnderReview`, `Reversed` |
| `paymentType` | enum | `InternalTransfer`, `DomesticTransfer`, `InternationalTransfer`, `BillPayment`, `MerchantPayment` |
| `currency` | string | `USD`, `EUR`, `GBP` |
| `dateFrom`, `dateTo` | ISO date/time | Transaction date range (UTC) |
| `sortBy` | string | `transactionDate` (default), `amount`, `createdAt`, `status` |
| `sortOrder` | `asc` \| `desc` | Default `desc` |

Returns a paged result of `Transaction`: `id`, `transactionId`, `referenceNumber`, `customerReference`, `paymentType`, `sourceAccountReference`, `destinationAccountReference`, `amount`, `currency`, `transactionDateUtc`, `paymentChannel`, `status`, `failureReason`, `processingReference`, `createdAtUtc`, `updatedAtUtc`, `openExceptionCount`, `retryAttemptCount`.

Example:
```bash
curl -s "http://localhost:5000/api/v1/transactions?status=Failed&sortBy=amount&sortOrder=desc&page=1&pageSize=10" -b cookies.txt
```

### `GET /transactions/{id}` — any authenticated role
`id` is the GUID `id` field (not `transactionId`). Returns:
```json
{
  "transaction": { },
  "history": [{ "id": "…", "fromStatus": "Pending", "toStatus": "Failed", "reason": "Simulated processor declined the payment: insufficient funds.", "changedBy": "System", "changedAtUtc": "…" }],
  "exceptions": [{ "id": "…", "exceptionCode": "EXC-2026-0001", "category": "InsufficientFunds", "severity": "Low", "status": "Open", "assignedAnalystName": null, "createdAtUtc": "…" }],
  "retryAttempts": [{ "id": "…", "transactionId": "…", "transactionReference": "PAY-…", "attemptNumber": 1, "status": "Failed", "outcomeMessage": "…", "isSimulated": true, "requestedBy": "Priya Sharma", "requestedAtUtc": "…", "completedAtUtc": "…" }],
  "isRetryEligible": true,
  "retriesRemaining": 3
}
```
`404` when not found.

### `GET /transactions/{id}/history`
Array of status history entries (oldest first).

### `GET /transactions/{id}/exceptions`
Array of `ExceptionSummary` for the payment.

### `POST /transactions/{id}/retry` — Ops only, rate limit `sensitive` (60/min per IP)
Header: `Idempotency-Key: <unique key, max 100 chars>`. Required: missing/invalid → `400`.

Request body: none (`{}`). Response `200`:
```json
{
  "transactionId": "…",
  "transactionReference": "PAY-…",
  "attempt": { "id": "…", "transactionId": "…", "transactionReference": "PAY-…", "attemptNumber": 1, "status": "Succeeded", "outcomeMessage": "Simulated processor accepted the retry.", "isSimulated": true, "requestedBy": "Priya Sharma", "requestedAtUtc": "…", "completedAtUtc": "…" },
  "transactionStatus": "Completed",
  "succeeded": true,
  "idempotentReplay": false,
  "retriesRemaining": 2,
  "message": "Simulated retry succeeded."
}
```
Rules: payment must exist (`404`) and be `Failed` with fewer than 3 attempts (`409` otherwise). Repeating the request with the same `Idempotency-Key` returns the original result with `idempotentReplay: true` and creates no new attempt, audit entry or payment. Outcome rules are in [BUSINESS_WORKFLOWS.md](BUSINESS_WORKFLOWS.md#3-payment-retries).

```bash
curl -s -X POST "http://localhost:5000/api/v1/transactions/{id}/retry" \
  -b cookies.txt -H "X-XSRF-TOKEN: $TOKEN" -H "Idempotency-Key: $(uuidgen)" -H "Content-Type: application/json" -d '{}'
```

### `GET /transactions/{id}/retry-history`
Array of `RetryAttempt` for the payment, ordered by attempt number.

### `GET /payment-retries` — any authenticated role
Paged list of all retry attempts. Query: `page`, `pageSize`, `status` (`Succeeded` \| `Failed`), `search` (transaction reference, transaction ID, requested by, outcome message). Ordered newest first. Each item includes `transactionId` (GUID), `transactionReference`, `attemptNumber`, `status`, `outcomeMessage`, `isSimulated`, `requestedBy`, `requestedAtUtc`, `completedAtUtc`.

## Exceptions

### `GET /exceptions` — any authenticated role
Query: `page`, `pageSize`, `search` (exception code, transaction reference, description, root cause), `status`, `category`, `severity`, `assignedAnalystId`, `openOnly` (bool), `sortBy` (`createdAt` default, `severity`, `status`), `sortOrder`. Returns paged `ExceptionDto`:
`id`, `exceptionCode`, `transactionId` (GUID), `transactionReference`, `paymentType`, `transactionAmount`, `transactionCurrency`, `transactionStatus`, `category`, `severity`, `description`, `rootCause`, `assignedAnalystId`, `assignedAnalystName`, `status`, `resolutionReason`, `resolutionNotes`, `createdAtUtc`, `updatedAtUtc`, `resolvedAtUtc`, `noteCount`.

### `GET /exceptions/{id}` — any authenticated role
Returns:
```json
{
  "exception": { },
  "transaction": { },
  "notes": [{ "id": "…", "authorId": "…", "authorName": "Priya Sharma", "note": "Checked the beneficiary account.", "createdAtUtc": "…" }],
  "history": [{ "id": "…", "action": "ExceptionCreated", "previousValue": null, "newValue": "Open", "performedBy": "Priya Sharma", "timestampUtc": "…", "description": "…" }],
  "allowedNextStatuses": ["Assigned", "Investigating", "Resolved", "Rejected"]
}
```

### `POST /exceptions` — Ops only
```json
{ "transactionId": "<transaction GUID>", "category": "InsufficientFunds", "severity": "High", "description": "Customer reports a failed transfer.", "rootCause": "Optional text" }
```
`201 Created` with `ExceptionDto`. Only one open exception per payment is allowed; a second open one returns `409`. The code is generated as `EXC-{year}-{sequence:D4}`. The creation is audited.

### `PUT /exceptions/{id}/assign` — Ops only
```json
{ "analystId": "<user id from GET /users/analysts>" }
```
The user must hold the `OperationsAnalyst` role (or be a valid operations user) — an invalid analyst returns `400`. Assigning an `Open` exception moves it to `Assigned`. Returns the updated `ExceptionDto`.

### `PUT /exceptions/{id}/status` — Ops only
```json
{ "status": "Investigating", "note": "Optional note stored with the transition" }
```
Allowed transitions are defined by `ExceptionPolicy` (see [BUSINESS_WORKFLOWS.md](BUSINESS_WORKFLOWS.md#2-exception-workflow)). `Resolved` is **not** accepted here (`400`/`409`): use `POST /exceptions/{id}/resolve`. Invalid transitions return `409`. Returns the updated `ExceptionDto`.

### `PUT /exceptions/{id}/severity` — Ops only *(additional endpoint)*
```json
{ "severity": "Critical" }
```
Returns the updated `ExceptionDto`. Audited with previous and new value.

### `POST /exceptions/{id}/notes` — Ops only
```json
{ "note": "Beneficiary bank confirmed the account is valid." }
```
`201`/`200` with the created note (`ExceptionNoteDto`). Note text is required (max 2000 characters) and is audited.

### `POST /exceptions/{id}/resolve` — Ops only
```json
{ "resolutionReason": "Payment retried successfully", "resolutionNotes": "Simulated retry completed; customer notified." }
```
Both fields are required. Sets status `Resolved`, `resolvedAtUtc`, and stores reason/notes. Resolving an already resolved exception returns `409`. Returns the updated `ExceptionDto`.

## Reconciliation

### `POST /reconciliation/import` — Ops only, rate limit `sensitive`
`multipart/form-data` with one file field named `file` (`.csv`, size limited to 2 MB).
CSV header (exact names, case-insensitive):
`SettlementId,ExternalReference,TransactionReference,Amount,Currency,SettlementDate,Status,SourceSystem`
- `SettlementDate`: `yyyy-MM-dd` (UTC). `Status`: `Settled`, `Pending` or `Returned`. `Amount`: positive decimal. `Currency`: 3-letter code.
- Invalid rows reject the whole file with `400` and a message that names the row and problem. Empty file → `400`.

Response `200`:
```json
{
  "batchId": "…",
  "fileName": "settlement-records.csv",
  "totalSettlementRecords": 15,
  "matched": 0,
  "amountMismatch": 0,
  "missingInternalTransaction": 15,
  "missingSettlementRecord": 0,
  "pendingReview": 1,
  "totalDiscrepancies": 16,
  "importedAtUtc": "…",
  "results": [ { "id": "…", "importBatchId": "…", "externalReference": "…", "settlementId": "…", "transactionReference": "PAY-…", "transactionId": null, "settlementRecordId": "…", "status": "MissingInternalTransaction", "internalAmount": null, "settlementAmount": 1250.50, "amountDifference": null, "currency": "USD", "description": "…", "isResolved": false, "resolutionNotes": null, "resolvedBy": null, "resolvedAtUtc": null, "createdAtUtc": "…", "updatedAtUtc": "…" } ]
}
```
(The example counts illustrate the shape for `sample-data/settlement-records.csv`, whose references do not exist in the demo database.)

```bash
curl -s -X POST "http://localhost:5000/api/v1/reconciliation/import" \
  -b cookies.txt -H "X-XSRF-TOKEN: $TOKEN" -F "file=@sample-data/settlement-records.csv"
```

### `GET /reconciliation` — any authenticated role
Query: `page`, `pageSize`, `search` (references, settlement ID, description), `status` (`Matched`, `AmountMismatch`, `MissingInternalTransaction`, `MissingSettlementRecord`, `PendingReview`), `isResolved` (bool), `importBatchId` (GUID). Returns paged `ReconciliationResult`.

### `GET /reconciliation/{id}` — any authenticated role
Returns `{ "result": ReconciliationResult, "settlementRecord": SettlementRecord | null, "transaction": Transaction | null }`.

### `POST /reconciliation/{id}/resolve` — Ops only
```json
{ "resolutionNotes": "Corrected amount confirmed with settlement team." }
```
Only discrepancies (status other than `Matched`) that are not yet resolved can be resolved (`409` otherwise). Sets `isResolved`, `resolutionNotes`, `resolvedBy`, `resolvedAtUtc`. Returns the updated `ReconciliationResult`.

### `GET /reconciliation/sample-file` — any authenticated role
Returns a CSV sample (text/csv) with the correct header. The Angular UI also offers this download.

## Audit trail — Admin and Auditor only

### `GET /audit`
Query: `page`, `pageSize`, `search` (description, entity ID, action, performed by), `entityType`, `action`, `from` (ISO date/time), `to` (ISO date/time), `sortOrder` (`desc` default, `asc`). Returns paged `AuditLog`: `id`, `entityType`, `entityId`, `action`, `previousValue`, `newValue`, `performedBy`, `timestampUtc`, `description`.

Example actions: `LoginSucceeded`, `LoginFailed`, `Logout`, `UserCreated`, `UserRoleChanged`, `TransactionStatusChanged`, `ExceptionCreated`, `ExceptionAssigned`, `ExceptionPriorityChanged`, `ExceptionStatusChanged`, `ExceptionNoteAdded`, `ExceptionResolved`, `PaymentRetrySucceeded`, `PaymentRetryFailed`, `SettlementImport`, `ReconciliationCompleted`, `ReconciliationResolved`.

### `GET /audit/{id}`
Returns one `AuditLog` or `404`. There are no write endpoints: the audit trail is append-only.

## Users — Administrator only (except `analysts`)

### `GET /users`
Returns all users: `[{ "id", "email", "fullName", "role", "createdAtUtc" }]`.

### `GET /users/analysts` — Admin or Analyst
Returns users with the OperationsAnalyst role, used to fill the assignment dropdown.

### `POST /users`
```json
{ "email": "new.analyst@bankops360.demo", "fullName": "New Analyst", "password": "StrongPass#2026", "role": "OperationsAnalyst" }
```
Password must be at least 10 characters with upper case, lower case, a digit and a symbol. `role` must be `Administrator`, `OperationsAnalyst` or `Auditor`. Returns `201` with `UserDto`. Duplicate email → `409`.

### `PUT /users/{id}/role`
```json
{ "role": "Auditor" }
```
Returns the updated `UserDto`. Demoting the last remaining administrator → `409`.

## Health

### `GET /health` — anonymous
`200` `{ "status": "Healthy", "database": "Connected", "timestampUtc": "…" }` when the database is reachable; `503` with `"status": "Unhealthy"` otherwise. Used as the Render health check path.
