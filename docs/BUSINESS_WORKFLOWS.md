# Business Workflows

This document describes the operational rules implemented in the API. They are enforced on the server and covered by automated tests. Payment processing and retries are **simulated**.

## 1. Payment lifecycle

A payment (`Transaction`) has one of five statuses: `Completed`, `Pending`, `Failed`, `UnderReview`, `Reversed`.

```mermaid
stateDiagram-v2
    [*] --> Pending: Payment created
    Pending --> Completed: Processor accepts
    Pending --> Failed: Processor declines / timeout / invalid data
    Pending --> UnderReview: Flagged for compliance or review
    Pending --> Reversed: Reversed before completion
    Failed --> Pending: Simulated retry accepted (retry sets Completed via history)
    Failed --> UnderReview: Moved to review
    Failed --> Reversed: Reversed after failure
    UnderReview --> Completed: Review approves
    UnderReview --> Failed: Review declines
    UnderReview --> Reversed: Reversed during review
    Completed --> Reversed: Reversal
    Reversed --> [*]
    Completed --> [*]
```

Rules in `PaymentPolicy`:
- Allowed transitions: `Pending → Completed | Failed | UnderReview | Reversed`; `Failed → Pending | UnderReview | Reversed`; `UnderReview → Completed | Failed | Reversed`; `Completed → Reversed`; `Reversed` is final.
- Each transition writes a `TransactionStatusHistory` row (`FromStatus`, `ToStatus`, `Reason`, `ChangedBy`).
- A payment can be retried only when `Status == Failed` and it has fewer than `MaxRetryAttempts = 3` attempts.

## 2. Exception workflow

Exception statuses: `Open`, `Assigned`, `Investigating`, `PendingApproval`, `Resolved`, `Rejected`.

```mermaid
stateDiagram-v2
    [*] --> Open: Created manually or automatically
    Open --> Assigned: Assigned to an analyst
    Open --> Investigating: Work starts
    Open --> Resolved: Resolve with reason and notes
    Open --> Rejected: Rejected with reason
    Assigned --> Investigating: Work starts
    Assigned --> Resolved: Resolve with reason and notes
    Assigned --> Rejected: Rejected with reason
    Assigned --> Open: Unassigned
    Investigating --> PendingApproval: Needs approval
    Investigating --> Resolved: Resolve with reason and notes
    Investigating --> Rejected: Rejected with reason
    PendingApproval --> Resolved: Approved and resolved
    PendingApproval --> Rejected: Rejected
    PendingApproval --> Investigating: Returned for more work
    Rejected --> Open: Reopened
    Resolved --> [*]
```

Implemented by `ExceptionPolicy` and `ExceptionManagementService`:
- **Open exceptions** are `Open`, `Assigned`, `Investigating`, `PendingApproval`. `Resolved` is terminal. `Rejected` can only go back to `Open`.
- `PUT /exceptions/{id}/status` accepts only the transitions above, excluding `Resolved` (the service rejects setting `Resolved` through this endpoint; resolving must use `POST /exceptions/{id}/resolve` with a resolution reason and notes).
- Assigning an analyst: the target user must exist and hold the `OperationsAnalyst` role. Assigning an `Open` exception sets it to `Assigned` and stores the analyst. Only one open exception per payment is allowed; creating a second returns `409`.
- **Notes** are append-only and show in the history timeline with the author and time.
- **Priority change** (`PUT /exceptions/{id}/severity`) is always allowed for ops roles and is audited with previous and new value.
- **Resolve** sets status `Resolved`, records `resolutionReason`, `resolutionNotes` and `resolvedAtUtc` in one step.
- Every action writes an `AuditLog` row (`ExceptionCreated`, `ExceptionAssigned`, `ExceptionPriorityChanged`, `ExceptionStatusChanged`, `ExceptionNoteAdded`, `ExceptionResolved`). The detail `history` array is built from these rows.
- **Automatic creation:** creating an exception for a failed payment happens in two cases:
  1. When a manual create request is made for the payment (the UI "Open exception" action; detail is pre-filled with the failure reason).
  2. When a **simulated retry fails** and the payment has no open exception: the retry service creates one with the category derived from the failure reason and the default severity for that category.

  If an open exception already exists for the payment, no second exception is created.
- Category default from a failure reason (`ExceptionPolicy.CategoryForFailure`): "insufficient" → `InsufficientFunds`; "beneficiary"/"account"/"iban" → `InvalidBeneficiary`; "timeout"/"timed out" → `ProcessingTimeout`; "duplicate" → `DuplicateTransaction`; "settlement" → `SettlementMismatch`; "compliance"/"sanction"/"review" → `ComplianceReview`; otherwise `TechnicalFailure`.
- Default severity (`ExceptionPolicy.SeverityForCategory`): `ComplianceReview` → Critical; `DuplicateTransaction`, `SettlementMismatch`, `TechnicalFailure` → High; `ProcessingTimeout`, `InvalidBeneficiary` → Medium; others → Low.

## 3. Payment retries

```mermaid
sequenceDiagram
    autonumber
    participant U as Operations user (Angular)
    participant API as TransactionsController
    participant S as PaymentRetryService
    participant DB as PostgreSQL (transaction)
    participant SIM as DeterministicPaymentSimulator

    U->>API: POST /transactions/{id}/retry + Idempotency-Key
    API->>S: RetryAsync(id, key, currentUser)
    S->>S: Key present? (max 100 chars) else 400
    S->>DB: Load transaction + attempts + open exceptions
    alt Existing attempt with same (TransactionId, IdempotencyKey)
        S-->>U: 200 original result, idempotentReplay = true (no new rows)
    else Transaction not found
        S-->>U: 404
    else Not Failed or attempts >= 3
        S-->>U: 409 (not eligible / limit reached)
    else Eligible
        S->>SIM: Simulate(failure reason, next attempt number)
        SIM-->>S: Success or failure + message
        S->>DB: Begin transaction: insert PaymentRetryAttempt, update Transaction status, add TransactionStatusHistory, auto-create or resolve exception, add AuditLog, commit
        alt Success
            S-->>U: 200 transactionStatus = Completed, succeeded = true
        else Failure
            S-->>U: 200 transactionStatus = Failed, succeeded = false
        end
    end
```

Guarantees:
- **Idempotency:** unique indexes on `(TransactionId, IdempotencyKey)` and `(TransactionId, AttemptNumber)` back up the service check. Retrying the same key returns the stored attempt and result (`idempotentReplay: true`) with no new attempt, history, audit entry or exception. The Angular detail page creates a fresh key per click (`newIdempotencyKey()`), so an accidental double-submit of the same request is safe.
- **No duplicate payments:** a retry never inserts a new `Transaction`. It updates the existing payment and appends status history and a `PaymentRetryAttempt`.
- **Limit:** at most 3 attempts per payment. When the third attempt fails, the payment stays `Failed`, an exception exists (created or kept), and further retries return `409`.
- **Success effect:** the payment becomes `Completed` (history row, audit `PaymentRetrySucceeded`), any open exception for the payment is resolved automatically with the reason "Payment retry succeeded", and the retry attempt records `Succeeded`.
- **Failure effect:** the payment stays `Failed`, history and audit (`PaymentRetryFailed`) are written, and an exception is created only if one is not already open.

### Simulator rules (`DeterministicPaymentSimulator`)
The outcome depends only on the failure reason category and the attempt number. It is deterministic: the same input always gives the same result, so tests are stable and no randomness is needed.

| Failure reason category | Attempt 1 | Attempt 2 | Attempt 3 |
| --- | --- | --- | --- |
| `TechnicalFailure` | Succeeds | Succeeds | Succeeds |
| `ProcessingTimeout` | Succeeds | Succeeds | Succeeds |
| `InsufficientFunds` | Fails | Succeeds | Succeeds |
| `DuplicateTransaction` | Fails | Succeeds | Succeeds |
| `SettlementMismatch` | Fails | Succeeds | Succeeds |
| `InvalidBeneficiary` | Fails | Fails | Fails |
| `ComplianceReview` | Fails | Fails | Fails |

Every attempt and result is labelled as simulated in the API (`isSimulated: true`, "Simulated…" messages) and in the UI.

## 4. Reconciliation

```mermaid
flowchart TD
    A["Upload CSV (multipart file)"] --> B{"Extension .csv, size <= 2 MB, file not empty?"}
    B -- No --> B1["400 validation error"]
    B -- Yes --> C["Parse header and rows"]
    C --> D{"All rows valid?<br/>columns, amount > 0, currency, date, status"}
    D -- No --> D1["400 with row number and problem<br/>nothing imported"]
    D -- Yes --> E["Create import batch ID<br/>store SettlementRecords"]
    E --> F["For each settlement record"]
    F --> G{"Duplicate external reference?<br/>(in file or previous imports)"}
    G -- Yes --> R1["PendingReview"]
    G -- No --> H{"TransactionReference matches a payment?"}
    H -- No --> R2["MissingInternalTransaction"]
    H -- Yes --> I{"Amount and currency match?"}
    I -- No --> R3["AmountMismatch"]
    I -- Yes --> J{"Payment status Completed?"}
    J -- No --> R4["PendingReview"]
    J -- Yes --> R5["Matched"]
    E --> K["For each Completed payment in the<br/>file's settlement-date window with no record"]
    K --> R6["MissingSettlementRecord"]
    R1 --> S["Store ReconciliationResults + audit entries"]
    R2 --> S
    R3 --> S
    R4 --> S
    R5 --> S
    R6 --> S
    S --> T["Return batch summary and results"]
    T --> U["Operations user resolves discrepancies<br/>POST /reconciliation/{id}/resolve"]
    U --> V["IsResolved = true, notes, resolvedBy, resolvedAtUtc + audit"]
```

Details:
- **CSV format:** header `SettlementId,ExternalReference,TransactionReference,Amount,Currency,SettlementDate,Status,SourceSystem`; dates `yyyy-MM-dd`; status `Settled`, `Pending` or `Returned`; amount greater than zero; currency 3 letters.
- **All-or-nothing validation:** if any row is invalid, the request returns `400` with the row number and the problem, and no records are stored.
- **Matching precedence:** duplicate → reference not found → amount/currency mismatch → payment not `Completed` → matched. The first matching rule decides the result status.
- **Duplicate detection:** an external reference that appears more than once in the file, or that was already imported in an earlier batch, produces `PendingReview` rather than `Matched`.
- **Missing settlement record:** a `Completed` payment whose transaction date falls inside the file's settlement-date window (earliest to latest `SettlementDate` in the upload) and has no settlement record in the file yields `MissingSettlementRecord`. If a later upload supplies the record, it matches normally.
- **Sample file:** `GET /reconciliation/sample-file` (and `sample-data/settlement-records.csv`) contains valid rows with references that are **not** in the seeded database, so uploading it demonstrates `MissingInternalTransaction` and duplicate handling. To see `Matched` and `AmountMismatch`, export references and amounts from seeded payments into a CSV with the same header.
- **Manual resolution:** only non-`Matched`, unresolved results can be resolved; a note is required. Resolution writes an audit row (`ReconciliationResolved`) and updates the dashboard counts.

## 5. Audit trail rules

- Rows are only inserted, never updated or deleted (enforced in `AppDbContext.SaveChangesAsync`; no API for modification).
- Login success and failure (failed login records the attempted email as actor), logout, user creation and role changes, payment status changes, exception lifecycle, retry attempts, settlement imports and reconciliation resolutions are recorded.
- The audit list is visible to Administrator and Auditor. OperationsAnalyst receives `403` (per the API contract).
- Search covers description, entity ID, action and performed by; optional filters: entity type, action, from/to timestamps.

## 6. Roles and what "read-only" means for the Auditor

- The Auditor can view dashboard, transactions, exceptions, reconciliation, payment retries and the audit trail.
- The Auditor cannot create, assign, transition, resolve, retry, import or manage users. Every such request returns `403`, even if a client sends it directly. The Angular UI hides these actions and shows read-only notices.
- Analysts can do all operational actions and view the analyst list, but not the audit trail or user management.
- Administrators can do everything; the last administrator cannot be demoted.
