# Database

BankOps 360 uses **PostgreSQL** with **Entity Framework Core 8** (Npgsql provider). The schema is created and updated by EF Core migrations in `backend/src/BankOps360.Infrastructure/Migrations` (initial migration `20261228101521_InitialCreate`). The API applies pending migrations at startup when `Database:ApplyMigrationsOnStartup` is `true` (default).

Automated tests use SQLite in-memory with the same model. Table and column names are identical; provider-specific details (for example `timestamptz` vs `TEXT`) differ. All timestamps are stored in UTC.

## 1. Entity-relationship diagram

```mermaid
erDiagram
    ApplicationUser ||--o{ PaymentException : "assigned analyst"
    ApplicationUser ||--o{ ExceptionNote : "author"
    Transaction ||--o{ TransactionStatusHistory : "status changes"
    Transaction ||--o{ PaymentException : "has"
    Transaction ||--o{ PaymentRetryAttempt : "retry attempts"
    Transaction ||--o{ SettlementRecord : "matched settlement"
    Transaction ||--o{ ReconciliationResult : "matched result"
    PaymentException ||--o{ ExceptionNote : "notes"
    PaymentException ||--o{ AuditLog : "entity history (logical)"
    SettlementRecord ||--o| ReconciliationResult : "produces"
    Transaction ||--o{ ReconciliationResult : "internal side"
    ApplicationUser ||--o{ AuditLog : "performed by (name)"

    ApplicationUser {
        string Id PK
        string Email UK
        string FullName
        datetime CreatedAtUtc
    }
    Transaction {
        guid Id PK
        string TransactionId UK
        string ReferenceNumber UK
        string CustomerReference
        string PaymentType
        string PaymentChannel
        string Status
        string SourceAccountReference
        string DestinationAccountReference
        decimal Amount
        string Currency
        string FailureReason
        string ProcessingReference
        datetime TransactionDateUtc
        datetime CreatedAtUtc
        datetime UpdatedAtUtc
    }
    TransactionStatusHistory {
        guid Id PK
        guid TransactionId FK
        string FromStatus
        string ToStatus
        string Reason
        string ChangedBy
        datetime ChangedAtUtc
    }
    PaymentException {
        guid Id PK
        string ExceptionCode UK
        guid TransactionId FK
        string AssignedAnalystId FK
        string Category
        string Severity
        string Status
        string Description
        string RootCause
        string ResolutionReason
        string ResolutionNotes
        datetime CreatedAtUtc
        datetime UpdatedAtUtc
        datetime ResolvedAtUtc
    }
    ExceptionNote {
        guid Id PK
        guid PaymentExceptionId FK
        string AuthorId
        string AuthorName
        string Note
        datetime CreatedAtUtc
    }
    PaymentRetryAttempt {
        guid Id PK
        guid TransactionId FK
        int AttemptNumber
        string IdempotencyKey
        string Status
        string OutcomeMessage
        boolean IsSimulated
        string RequestedBy
        datetime RequestedAtUtc
        datetime CompletedAtUtc
    }
    SettlementRecord {
        guid Id PK
        guid ImportBatchId
        string SettlementId
        string ExternalReference
        string TransactionReference
        decimal Amount
        string Currency
        datetime SettlementDateUtc
        string Status
        string SourceSystem
        int SourceRowNumber
        datetime CreatedAtUtc
        guid MatchedTransactionId FK
    }
    ReconciliationResult {
        guid Id PK
        guid ImportBatchId
        guid SettlementRecordId FK
        guid TransactionId FK
        string ExternalReference
        string SettlementId
        string TransactionReference
        string Status
        decimal InternalAmount
        decimal SettlementAmount
        decimal AmountDifference
        string Currency
        string Description
        boolean IsResolved
        string ResolutionNotes
        string ResolvedBy
        datetime ResolvedAtUtc
        datetime CreatedAtUtc
        datetime UpdatedAtUtc
    }
    AuditLog {
        guid Id PK
        string EntityType
        string EntityId
        string Action
        string PreviousValue
        string NewValue
        string PerformedBy
        datetime TimestampUtc
        string Description
    }
```

Identity tables (`AspNetUsers`, `AspNetRoles`, `AspNetUserRoles`, `AspNetUserClaims`, `AspNetUserLogins`, `AspNetUserTokens`, `AspNetRoleClaims`) are created by ASP.NET Core Identity and are not shown in full.

## 2. Tables and rules

### Transactions
- Unique indexes: `TransactionId`, `ReferenceNumber`. Other indexes: `Status`, `TransactionDateUtc`, `Currency`.
- Enums (`PaymentType`, `PaymentChannel`, `Status`) are stored as strings (`HasConversion<string>()`), so the database is readable without lookup tables.
- `Amount` is `decimal(18,2)`; `Currency` is a 3-letter code (`USD`, `EUR`, `GBP`).
- Status values: `Completed`, `Pending`, `Failed`, `UnderReview`, `Reversed`.
- `UpdatedAtUtc` changes with each status change.

### TransactionStatusHistory
- One row per payment status change: `FromStatus` (nullable on creation), `ToStatus`, `Reason`, `ChangedBy` (display name), `ChangedAtUtc`.
- Index on `(TransactionId, ChangedAtUtc)`.

### PaymentExceptions
- Unique index on `ExceptionCode` (format `EXC-{year}-{sequence:D4}`). Indexes on `Status`, `Severity`, `AssignedAnalystId`, `CreatedAtUtc`.
- Enums stored as strings: `Category` (`InsufficientFunds`, `InvalidBeneficiary`, `ProcessingTimeout`, `DuplicateTransaction`, `SettlementMismatch`, `TechnicalFailure`, `ComplianceReview`), `Severity` (`Critical`, `High`, `Medium`, `Low`), `Status` (`Open`, `Assigned`, `Investigating`, `PendingApproval`, `Resolved`, `Rejected`).
- `AssignedAnalystId` is a nullable foreign key to the Identity user. `TransactionId` is required.
- `ResolvedAtUtc` is set by the resolve action. `ResolutionReason`/`ResolutionNotes` are required when resolving.

### ExceptionNotes
- `PaymentExceptionId` foreign key (cascade delete), `Note` up to 2000 characters, index on `(PaymentExceptionId, CreatedAtUtc)`.

### PaymentRetryAttempts
- Unique indexes: `(TransactionId, IdempotencyKey)` and `(TransactionId, AttemptNumber)`. These guarantee at the database level that a retry request cannot create duplicate attempts.
- `Status` is `Succeeded` or `Failed`; `IsSimulated` is always `true` for the current simulator.
- `OutcomeMessage` explains the simulated result. `RequestedBy` is the signed-in user's display name.

### SettlementRecords
- Created only from uploaded CSV files (and the seeder). `ImportBatchId` groups the records of one upload; indexes on `ExternalReference`, `TransactionReference`, `ImportBatchId`.
- `Status` values come from the CSV: `Settled`, `Pending`, `Returned`.
- `MatchedTransactionId` links a record to an internal transaction when the reference matched.

### ReconciliationResults
- One result per settlement record plus, when applicable, one result for a completed internal payment that has no settlement record in the file's settlement-date window (`MissingSettlementRecord`).
- `Status`: `Matched`, `AmountMismatch`, `MissingInternalTransaction`, `MissingSettlementRecord`, `PendingReview`.
- Discrepancy rows have `IsResolved = false` until an operations user resolves them (sets `IsResolved`, `ResolutionNotes`, `ResolvedBy`, `ResolvedAtUtc`).

### AuditLogs
- Append-only. `AppDbContext.SaveChangesAsync` inspects tracked `AuditLog` entries and throws if any are `Modified` or `Deleted`, so updates and deletes are rejected in code as well as by the API surface (there is no update or delete endpoint).
- Fields: `EntityType`, `EntityId` (string), `Action`, `PreviousValue`, `NewValue`, `PerformedBy`, `TimestampUtc`, `Description`. Indexed for newest-first search by entity, action and time in `AuditService`.
- Entity types used: `Transaction`, `PaymentException`, `PaymentRetryAttempt`, `ReconciliationResult`, `ReconciliationBatch`, `SettlementImport`, `ApplicationUser`.

### ApplicationUser (Identity)
- Extends `IdentityUser` with `FullName` (max 150, required) and `CreatedAtUtc`.
- Exactly one role per user in this demo: `Administrator`, `OperationsAnalyst`, or `Auditor`.
- The last administrator cannot be demoted (service rule). Demo users are created by the seeder; administrators can create more through the UI/API.

## 3. Seeding

`DbSeeder.SeedAsync` runs at startup when `SeedDemoData` is `true` (default). It anchors all dates to `DateTime.UtcNow` so the dashboard always shows recent activity.

- **Users:** `admin@bankops360.demo`, `analyst@bankops360.demo`, `analyst2@bankops360.demo`, `auditor@bankops360.demo`. Passwords default to the documented demo values unless `DemoUsers__AdminPassword`, `DemoUsers__AnalystPassword` or `DemoUsers__AuditorPassword` are set.
- **Transactions:** 120 synthetic payments. The pattern `i % 10` gives 2 failed, 1 pending, 1 under review, 1 reversed and 5 completed transactions per group of 10; dates spread over recent days with realistic payment types, channels, currencies and reference numbers.
- **Exceptions:** opened for failed and under-review payments with a category derived from the failure reason, a default severity, some assigned to analysts, and a mix of open, investigating, pending approval and resolved states. Notes and workflow audit entries are added.
- **Retry attempts:** a handful of failed payments have prior simulated attempts (including a successful attempt and a payment with the maximum of 3 attempts) so the retry list and eligibility rules are visible immediately.
- **Settlement records and reconciliation results:** synthetic settlement records and results across all discrepancy statuses provide material for the reconciliation screen and dashboard.
- **Audit logs:** logins, payments, exceptions, retries, imports and resolutions.
- **Idempotency:** if any transactions exist, the seeder skips operational data. Users are always checked, so a fresh database can be seeded by simply starting the API.

## 4. Migrations and connection strings

```bash
cd backend
dotnet tool restore
dotnet ef migrations add <Name> --project src/BankOps360.Infrastructure --startup-project src/BankOps360.API
dotnet ef database update --project src/BankOps360.Infrastructure --startup-project src/BankOps360.API
```

`ConnectionStringHelper.Normalize` accepts both Npgsql key=value strings (`Host=...;Port=...;Database=...;Username=...;Password=...`) and URL form (`postgres://user:password@host:port/database?sslmode=require`), which many hosted PostgreSQL providers issue. The API always reads the single setting `ConnectionStrings:DefaultConnection` / env var `ConnectionStrings__DefaultConnection`.

## 5. Verified vs not verified

- The EF Core model, migration and all queries are exercised by the 62 unit tests and 11 integration tests on SQLite in-memory.
- A real PostgreSQL instance (Docker container, Render PostgreSQL or external) was **not** available in the verification environment, so `dotnet ef database update` and the migration were not executed against PostgreSQL here. Queries are written to be provider-neutral (decimal sort cast to `double`, in-memory dashboard aggregation). Verify the first PostgreSQL run locally with `docker compose up` or against your hosted database.
