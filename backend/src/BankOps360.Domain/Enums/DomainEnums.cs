namespace BankOps360.Domain.Enums;

public enum PaymentType
{
    InternalTransfer,
    DomesticTransfer,
    InternationalTransfer,
    BillPayment,
    MerchantPayment
}

public enum PaymentStatus
{
    Completed,
    Pending,
    Failed,
    UnderReview,
    Reversed
}

public enum PaymentChannel
{
    MobileApp,
    InternetBanking,
    Branch,
    Api,
    Atm
}

public enum ExceptionCategory
{
    InsufficientFunds,
    InvalidBeneficiary,
    ProcessingTimeout,
    DuplicateTransaction,
    SettlementMismatch,
    TechnicalFailure,
    ComplianceReview
}

public enum ExceptionSeverity
{
    Critical,
    High,
    Medium,
    Low
}

public enum ExceptionStatus
{
    Open,
    Assigned,
    Investigating,
    PendingApproval,
    Resolved,
    Rejected
}

public enum RetryStatus
{
    Failed,
    Succeeded
}

public enum SettlementStatus
{
    Settled,
    Pending,
    Returned
}

public enum ReconciliationStatus
{
    Matched,
    AmountMismatch,
    MissingInternalTransaction,
    MissingSettlementRecord,
    PendingReview
}
