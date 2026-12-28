// Typed models that mirror the ASP.NET Core API DTOs (camelCase JSON, string enums).

export type Role = 'Administrator' | 'OperationsAnalyst' | 'Auditor';

export type PaymentStatus = 'Completed' | 'Pending' | 'Failed' | 'UnderReview' | 'Reversed';
export type PaymentType = 'InternalTransfer' | 'DomesticTransfer' | 'InternationalTransfer' | 'BillPayment' | 'MerchantPayment';
export type PaymentChannel = 'MobileApp' | 'InternetBanking' | 'Branch' | 'Api' | 'Atm';
export type ExceptionCategory =
  | 'InsufficientFunds'
  | 'InvalidBeneficiary'
  | 'ProcessingTimeout'
  | 'DuplicateTransaction'
  | 'SettlementMismatch'
  | 'TechnicalFailure'
  | 'ComplianceReview';
export type ExceptionSeverity = 'Critical' | 'High' | 'Medium' | 'Low';
export type ExceptionStatus = 'Open' | 'Assigned' | 'Investigating' | 'PendingApproval' | 'Resolved' | 'Rejected';
export type RetryStatus = 'Failed' | 'Succeeded';
export type ReconciliationStatus =
  | 'Matched'
  | 'AmountMismatch'
  | 'MissingInternalTransaction'
  | 'MissingSettlementRecord'
  | 'PendingReview';

export const ROLES: Role[] = ['Administrator', 'OperationsAnalyst', 'Auditor'];
export const PAYMENT_STATUSES: PaymentStatus[] = ['Completed', 'Pending', 'Failed', 'UnderReview', 'Reversed'];
export const PAYMENT_TYPES: PaymentType[] = [
  'InternalTransfer',
  'DomesticTransfer',
  'InternationalTransfer',
  'BillPayment',
  'MerchantPayment'
];
export const PAYMENT_CHANNELS: PaymentChannel[] = ['MobileApp', 'InternetBanking', 'Branch', 'Api', 'Atm'];
export const EXCEPTION_CATEGORIES: ExceptionCategory[] = [
  'InsufficientFunds',
  'InvalidBeneficiary',
  'ProcessingTimeout',
  'DuplicateTransaction',
  'SettlementMismatch',
  'TechnicalFailure',
  'ComplianceReview'
];
export const EXCEPTION_SEVERITIES: ExceptionSeverity[] = ['Critical', 'High', 'Medium', 'Low'];
export const EXCEPTION_STATUSES: ExceptionStatus[] = ['Open', 'Assigned', 'Investigating', 'PendingApproval', 'Resolved', 'Rejected'];
export const RECONCILIATION_STATUSES: ReconciliationStatus[] = [
  'Matched',
  'AmountMismatch',
  'MissingInternalTransaction',
  'MissingSettlementRecord',
  'PendingReview'
];
export const CURRENCIES = ['USD', 'EUR', 'GBP'];
export const MAX_RETRY_ATTEMPTS = 3;

export interface UserInfo {
  id: string;
  email: string;
  fullName: string;
  roles: Role[];
}

export interface User {
  id: string;
  email: string;
  fullName: string;
  role: Role;
  createdAtUtc: string;
}

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

export interface Transaction {
  id: string;
  transactionId: string;
  referenceNumber: string;
  customerReference: string;
  paymentType: PaymentType;
  sourceAccountReference: string;
  destinationAccountReference: string;
  amount: number;
  currency: string;
  transactionDateUtc: string;
  paymentChannel: PaymentChannel;
  status: PaymentStatus;
  failureReason: string | null;
  processingReference: string | null;
  createdAtUtc: string;
  updatedAtUtc: string;
  openExceptionCount: number;
  retryAttemptCount: number;
}

export interface TransactionHistory {
  id: string;
  fromStatus: PaymentStatus | null;
  toStatus: PaymentStatus;
  reason: string;
  changedBy: string;
  changedAtUtc: string;
}

export interface ExceptionSummary {
  id: string;
  exceptionCode: string;
  category: ExceptionCategory;
  severity: ExceptionSeverity;
  status: ExceptionStatus;
  assignedAnalystName: string | null;
  createdAtUtc: string;
}

export interface TransactionDetail {
  transaction: Transaction;
  history: TransactionHistory[];
  exceptions: ExceptionSummary[];
  retryAttempts: RetryAttempt[];
  isRetryEligible: boolean;
  retriesRemaining: number;
}

export interface TransactionQuery {
  page: number;
  pageSize: number;
  search?: string;
  status?: PaymentStatus | '';
  paymentType?: PaymentType | '';
  currency?: string;
  dateFrom?: string;
  dateTo?: string;
  sortBy?: string;
  sortOrder?: 'asc' | 'desc';
}

export interface RetryAttempt {
  id: string;
  transactionId: string;
  transactionReference: string;
  attemptNumber: number;
  status: RetryStatus;
  outcomeMessage: string;
  isSimulated: boolean;
  requestedBy: string;
  requestedAtUtc: string;
  completedAtUtc: string;
}

export interface RetryResult {
  transactionId: string;
  transactionReference: string;
  attempt: RetryAttempt;
  transactionStatus: PaymentStatus;
  succeeded: boolean;
  idempotentReplay: boolean;
  retriesRemaining: number;
  message: string;
}

export interface ExceptionItem {
  id: string;
  exceptionCode: string;
  transactionId: string;
  transactionReference: string;
  paymentType: PaymentType;
  transactionAmount: number;
  transactionCurrency: string;
  transactionStatus: PaymentStatus;
  category: ExceptionCategory;
  severity: ExceptionSeverity;
  description: string;
  rootCause: string | null;
  assignedAnalystId: string | null;
  assignedAnalystName: string | null;
  status: ExceptionStatus;
  resolutionReason: string | null;
  resolutionNotes: string | null;
  createdAtUtc: string;
  updatedAtUtc: string;
  resolvedAtUtc: string | null;
  noteCount: number;
}

export interface ExceptionNote {
  id: string;
  authorId: string;
  authorName: string;
  note: string;
  createdAtUtc: string;
}

export interface ExceptionAuditEntry {
  id: string;
  action: string;
  previousValue: string | null;
  newValue: string | null;
  performedBy: string;
  timestampUtc: string;
  description: string;
}

export interface ExceptionDetail {
  exception: ExceptionItem;
  transaction: Transaction;
  notes: ExceptionNote[];
  history: ExceptionAuditEntry[];
  allowedNextStatuses: ExceptionStatus[];
}

export interface ExceptionQuery {
  page: number;
  pageSize: number;
  search?: string;
  status?: ExceptionStatus | '';
  category?: ExceptionCategory | '';
  severity?: ExceptionSeverity | '';
  assignedAnalystId?: string;
  openOnly?: boolean;
  sortBy?: string;
  sortOrder?: 'asc' | 'desc';
}

export interface CreateExceptionRequest {
  transactionId: string;
  category: ExceptionCategory;
  severity: ExceptionSeverity;
  description: string;
  rootCause?: string;
}

export interface ReconciliationResult {
  id: string;
  importBatchId: string;
  externalReference: string | null;
  settlementId: string | null;
  transactionReference: string;
  transactionId: string | null;
  settlementRecordId: string | null;
  status: ReconciliationStatus;
  internalAmount: number | null;
  settlementAmount: number | null;
  amountDifference: number | null;
  currency: string;
  description: string;
  isResolved: boolean;
  resolutionNotes: string | null;
  resolvedBy: string | null;
  resolvedAtUtc: string | null;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface SettlementRecord {
  id: string;
  settlementId: string;
  externalReference: string;
  transactionReference: string;
  amount: number;
  currency: string;
  settlementDateUtc: string;
  status: string;
  sourceSystem: string;
  sourceRowNumber: number;
  createdAtUtc: string;
}

export interface ReconciliationDetail {
  result: ReconciliationResult;
  settlementRecord: SettlementRecord | null;
  transaction: Transaction | null;
}

export interface ReconciliationQuery {
  page: number;
  pageSize: number;
  search?: string;
  status?: ReconciliationStatus | '';
  isResolved?: boolean | '';
  importBatchId?: string;
}

export interface ImportResult {
  batchId: string;
  fileName: string;
  totalSettlementRecords: number;
  matched: number;
  amountMismatch: number;
  missingInternalTransaction: number;
  missingSettlementRecord: number;
  pendingReview: number;
  totalDiscrepancies: number;
  importedAtUtc: string;
  results: ReconciliationResult[];
}

export interface AuditLog {
  id: string;
  entityType: string;
  entityId: string;
  action: string;
  previousValue: string | null;
  newValue: string | null;
  performedBy: string;
  timestampUtc: string;
  description: string;
}

export interface AuditQuery {
  page: number;
  pageSize: number;
  search?: string;
  entityType?: string;
  action?: string;
  from?: string;
  to?: string;
  sortOrder?: 'asc' | 'desc';
}

export interface RecentFailedPayment {
  id: string;
  transactionId: string;
  referenceNumber: string;
  paymentType: PaymentType;
  amount: number;
  currency: string;
  failureReason: string | null;
  transactionDateUtc: string;
}

export interface HighPriorityException {
  id: string;
  exceptionCode: string;
  transactionReference: string;
  category: ExceptionCategory;
  severity: ExceptionSeverity;
  status: ExceptionStatus;
  assignedAnalystName: string | null;
  createdAtUtc: string;
}

export interface ReconciliationSummary {
  totalResults: number;
  matched: number;
  amountMismatch: number;
  missingInternalTransaction: number;
  missingSettlementRecord: number;
  pendingReview: number;
  resolved: number;
}

export interface DashboardSummary {
  totalTransactions: number;
  totalTransactionValue: number;
  completedTransactions: number;
  pendingTransactions: number;
  failedTransactions: number;
  underReviewTransactions: number;
  reversedTransactions: number;
  openExceptions: number;
  resolvedExceptions: number;
  reconciliationDiscrepancies: number;
  unresolvedReconciliationDiscrepancies: number;
  paymentSuccessRate: number;
  generatedAtUtc: string;
  recentFailedPayments: RecentFailedPayment[];
  highPriorityExceptions: HighPriorityException[];
  reconciliation: ReconciliationSummary;
}

export interface TrendPoint {
  date: string;
  transactionCount: number;
  totalValue: number;
  completedCount: number;
  failedCount: number;
  pendingCount: number;
}

export interface StatusCount {
  label: string;
  count: number;
  totalValue: number;
}

export interface TransactionTrends {
  daily: TrendPoint[];
  statusDistribution: StatusCount[];
}

export interface ExceptionBreakdown {
  byCategory: { category: ExceptionCategory; total: number; open: number; resolved: number }[];
  bySeverity: { severity: ExceptionSeverity; open: number }[];
  byStatus: { status: ExceptionStatus; count: number }[];
}
