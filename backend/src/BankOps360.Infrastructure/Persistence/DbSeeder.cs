using BankOps360.Application.Interfaces;
using BankOps360.Domain.Entities;
using BankOps360.Domain.Enums;
using BankOps360.Domain.Rules;
using BankOps360.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BankOps360.Infrastructure.Persistence;

/// <summary>
/// Creates synthetic demonstration data: roles, demo users, transactions, exceptions, retries,
/// settlement records, reconciliation results and audit records. All names, references and amounts
/// are fake. The seeder is idempotent: it creates users only when missing and skips operational
/// data when transactions already exist.
/// </summary>
public static class DbSeeder
{
    private const string SystemUser = "system";

    public static async Task SeedAsync(IServiceProvider services, IConfiguration config, ILogger logger)
    {
        using var scope = services.CreateScope();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        foreach (var role in Roles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
            }
        }

        var adminPassword = PasswordOrDefault(config["DemoUsers:AdminPassword"], "Admin#2026");
        var analystPassword = PasswordOrDefault(config["DemoUsers:AnalystPassword"], "Analyst#2026");
        var auditorPassword = PasswordOrDefault(config["DemoUsers:AuditorPassword"], "Auditor#2026");

        var admin = await EnsureUserAsync(userManager, "admin@bankops360.demo", adminPassword, "Aarav Mehta", Roles.Administrator);
        var analyst = await EnsureUserAsync(userManager, "analyst@bankops360.demo", analystPassword, "Priya Sharma", Roles.OperationsAnalyst);
        var analyst2 = await EnsureUserAsync(userManager, "analyst2@bankops360.demo", analystPassword, "Daniel Okafor", Roles.OperationsAnalyst);
        var auditor = await EnsureUserAsync(userManager, "auditor@bankops360.demo", auditorPassword, "Sofia Alvarez", Roles.Auditor);

        if (await db.Transactions.AnyAsync())
        {
            logger.LogInformation("Demo data already exists; seeding skipped.");
            return;
        }

        var now = DateTime.UtcNow;
        var today = now.Date;
        var random = new Random(360);
        var transactions = new List<Transaction>();
        var statusHistory = new List<TransactionStatusHistory>();
        var exceptions = new List<PaymentException>();
        var notes = new List<ExceptionNote>();
        var retryAttempts = new List<PaymentRetryAttempt>();
        var auditLogs = new List<AuditLog>();
        var settlementRecords = new List<SettlementRecord>();
        var reconciliationResults = new List<ReconciliationResult>();

        var failureDetails = new Dictionary<ExceptionCategory, string>
        {
            [ExceptionCategory.InsufficientFunds] = "Insufficient funds in source account",
            [ExceptionCategory.InvalidBeneficiary] = "Invalid beneficiary account reference",
            [ExceptionCategory.ProcessingTimeout] = "Processing timeout at payment processor",
            [ExceptionCategory.DuplicateTransaction] = "Duplicate transaction suspected by payment engine",
            [ExceptionCategory.SettlementMismatch] = "Settlement amount mismatch reported by clearing",
            [ExceptionCategory.TechnicalFailure] = "Technical failure at payment gateway",
            [ExceptionCategory.ComplianceReview] = "Compliance review required: sanctions screening alert"
        };
        var failedCategories = new[]
        {
            ExceptionCategory.InsufficientFunds, ExceptionCategory.InvalidBeneficiary, ExceptionCategory.ProcessingTimeout,
            ExceptionCategory.DuplicateTransaction, ExceptionCategory.SettlementMismatch, ExceptionCategory.TechnicalFailure,
            ExceptionCategory.ComplianceReview
        };

        var customers = Enumerable.Range(1, 40).Select(n => $"CUST-{n:D4}").ToArray();
        var exceptionSequence = 0;
        var failedOrdinal = 0;
        var underReviewOrdinal = 0;
        var completedReviewOrdinal = 0;

        PaymentException NewException(Transaction tx, ExceptionCategory category, ExceptionSeverity severity, string description, string rootCause, DateTime createdAt)
        {
            exceptionSequence++;
            var exception = new PaymentException
            {
                Id = Guid.NewGuid(),
                ExceptionCode = $"EXC-{createdAt.Year}-{exceptionSequence:D4}",
                TransactionId = tx.Id,
                Transaction = tx,
                Category = category,
                Severity = severity,
                Description = description,
                RootCause = rootCause,
                Status = ExceptionStatus.Open,
                CreatedAtUtc = createdAt,
                UpdatedAtUtc = createdAt
            };
            exceptions.Add(exception);
            return exception;
        }

        void AddAudit(string entityType, string entityId, string action, string performedBy, string? previous, string? next, string description, DateTime at)
        {
            auditLogs.Add(new AuditLog
            {
                Id = Guid.NewGuid(),
                EntityType = entityType,
                EntityId = entityId,
                Action = action,
                PerformedBy = performedBy,
                PreviousValue = previous,
                NewValue = next,
                Description = description,
                TimestampUtc = at
            });
        }

        // ---------- 120 synthetic transactions over the last 21 days ----------
        var types = new[]
        {
            PaymentType.InternalTransfer, PaymentType.DomesticTransfer, PaymentType.InternationalTransfer,
            PaymentType.BillPayment, PaymentType.MerchantPayment, PaymentType.InternalTransfer,
            PaymentType.DomesticTransfer, PaymentType.MerchantPayment, PaymentType.BillPayment,
            PaymentType.DomesticTransfer
        };
        var channels = new[] { PaymentChannel.MobileApp, PaymentChannel.InternetBanking, PaymentChannel.Api, PaymentChannel.Branch, PaymentChannel.Atm };
        var currencies = new[] { "USD", "USD", "USD", "USD", "EUR", "GBP" };

        for (var i = 0; i < 120; i++)
        {
            // 24 failed, 12 pending, 12 under review, 12 reversed and 60 completed transactions.
            var status = (i % 10) switch
            {
                0 or 1 => PaymentStatus.Failed,
                2 => PaymentStatus.Pending,
                3 => PaymentStatus.UnderReview,
                4 => PaymentStatus.Reversed,
                _ => PaymentStatus.Completed
            };

            var paymentType = types[i % types.Length];
            var channel = channels[random.Next(channels.Length)];
            var currency = currencies[random.Next(currencies.Length)];
            var daysAgo = random.Next(0, 21);
            var transactionDate = today.AddDays(-daysAgo).AddHours(random.Next(7, 22)).AddMinutes(random.Next(0, 60));
            if (transactionDate > now)
            {
                transactionDate = now.AddMinutes(-random.Next(10, 300));
            }

            var amount = paymentType switch
            {
                PaymentType.InternalTransfer => Math.Round((decimal)(random.NextDouble() * 2450 + 50), 2),
                PaymentType.DomesticTransfer => Math.Round((decimal)(random.NextDouble() * 8900 + 100), 2),
                PaymentType.InternationalTransfer => Math.Round((decimal)(random.NextDouble() * 24500 + 500), 2),
                PaymentType.BillPayment => Math.Round((decimal)(random.NextDouble() * 780 + 20), 2),
                _ => Math.Round((decimal)(random.NextDouble() * 2985 + 15), 2)
            };

            var tx = new Transaction
            {
                Id = Guid.NewGuid(),
                TransactionId = $"TXN-{today.Year}-{i + 1:D6}",
                ReferenceNumber = $"PAY-{transactionDate:yyyyMMdd}-{i + 1:D4}",
                CustomerReference = customers[random.Next(customers.Length)],
                PaymentType = paymentType,
                SourceAccountReference = $"ACC-SYN-{100000 + random.Next(1, 9000)}",
                DestinationAccountReference = $"ACC-SYN-{200000 + random.Next(1, 9000)}",
                Amount = amount,
                Currency = currency,
                TransactionDateUtc = transactionDate,
                PaymentChannel = channel,
                Status = status,
                ProcessingReference = $"PROC-{today:yyyyMMdd}-{i + 1:D6}",
                CreatedAtUtc = transactionDate,
                UpdatedAtUtc = transactionDate
            };
            transactions.Add(tx);

            statusHistory.Add(new TransactionStatusHistory
            {
                Id = Guid.NewGuid(),
                TransactionId = tx.Id,
                Transaction = tx,
                FromStatus = null,
                ToStatus = PaymentStatus.Pending,
                Reason = "Payment accepted and queued for processing.",
                ChangedBy = "Payment Gateway",
                ChangedAtUtc = transactionDate
            });

            PaymentException? primaryException = null;

            if (status == PaymentStatus.Failed)
            {
                var category = failedCategories[failedOrdinal % failedCategories.Length];
                failedOrdinal++;
                var reason = failureDetails[category];
                var failedAt = transactionDate.AddMinutes(random.Next(1, 6));
                tx.FailureReason = reason;
                tx.UpdatedAtUtc = failedAt;

                statusHistory.Add(new TransactionStatusHistory
                {
                    Id = Guid.NewGuid(),
                    TransactionId = tx.Id,
                    Transaction = tx,
                    FromStatus = PaymentStatus.Pending,
                    ToStatus = PaymentStatus.Failed,
                    Reason = reason,
                    ChangedBy = "Payment Processor",
                    ChangedAtUtc = failedAt
                });

                primaryException = NewException(tx, category, ExceptionPolicy.SeverityForCategory(category),
                    $"Payment {tx.ReferenceNumber} failed: {reason}.", reason, failedAt.AddSeconds(30));
            }
            else if (status == PaymentStatus.Completed)
            {
                statusHistory.Add(new TransactionStatusHistory
                {
                    Id = Guid.NewGuid(),
                    TransactionId = tx.Id,
                    Transaction = tx,
                    FromStatus = PaymentStatus.Pending,
                    ToStatus = PaymentStatus.Completed,
                    Reason = "Payment processed successfully.",
                    ChangedBy = "Payment Processor",
                    ChangedAtUtc = transactionDate.AddMinutes(random.Next(1, 8))
                });

                // A few completed payments were reviewed after settlement (resolved compliance/duplicate checks).
                if (i % 20 == 5 && completedReviewOrdinal < 5)
                {
                    var category = completedReviewOrdinal % 2 == 0 ? ExceptionCategory.ComplianceReview : ExceptionCategory.DuplicateTransaction;
                    completedReviewOrdinal++;
                    var createdAt = transactionDate.AddHours(3);
                    var exception = NewException(tx, category, ExceptionPolicy.SeverityForCategory(category),
                        $"Post-payment review raised for {tx.ReferenceNumber}: possible {(category == ExceptionCategory.ComplianceReview ? "compliance alert" : "duplicate submission")}.",
                        category == ExceptionCategory.ComplianceReview ? "Automated screening alert" : "Possible double submission from the same channel",
                        createdAt);
                    exception.Status = ExceptionStatus.Resolved;
                    exception.AssignedAnalystId = analyst.Id;
                    exception.AssignedAnalyst = analyst;
                    exception.ResolutionReason = "No action required";
                    exception.ResolutionNotes = "Reviewed supporting records; the payment is legitimate and has no duplicate.";
                    exception.ResolvedAtUtc = createdAt.AddHours(2);
                    exception.UpdatedAtUtc = createdAt.AddHours(2);
                }
            }
            else if (status == PaymentStatus.UnderReview)
            {
                var reviewAt = transactionDate.AddMinutes(random.Next(2, 10));
                statusHistory.Add(new TransactionStatusHistory
                {
                    Id = Guid.NewGuid(),
                    TransactionId = tx.Id,
                    Transaction = tx,
                    FromStatus = PaymentStatus.Pending,
                    ToStatus = PaymentStatus.UnderReview,
                    Reason = "Flagged by automated monitoring for manual review.",
                    ChangedBy = "Payment Processor",
                    ChangedAtUtc = reviewAt
                });

                var category = underReviewOrdinal % 2 == 0 ? ExceptionCategory.ComplianceReview : ExceptionCategory.DuplicateTransaction;
                underReviewOrdinal++;
                primaryException = NewException(tx, category, ExceptionPolicy.SeverityForCategory(category),
                    $"Payment {tx.ReferenceNumber} is under review: {(category == ExceptionCategory.ComplianceReview ? "sanctions screening alert" : "possible duplicate transaction")}.",
                    category == ExceptionCategory.ComplianceReview ? "Compliance screening alert" : "Duplicate submission detected by risk engine",
                    reviewAt.AddMinutes(5));
            }
            else if (status == PaymentStatus.Reversed)
            {
                var completedAt = transactionDate.AddMinutes(random.Next(1, 6));
                statusHistory.Add(new TransactionStatusHistory
                {
                    Id = Guid.NewGuid(),
                    TransactionId = tx.Id,
                    Transaction = tx,
                    FromStatus = PaymentStatus.Pending,
                    ToStatus = PaymentStatus.Completed,
                    Reason = "Payment processed successfully.",
                    ChangedBy = "Payment Processor",
                    ChangedAtUtc = completedAt
                });
                statusHistory.Add(new TransactionStatusHistory
                {
                    Id = Guid.NewGuid(),
                    TransactionId = tx.Id,
                    Transaction = tx,
                    FromStatus = PaymentStatus.Completed,
                    ToStatus = PaymentStatus.Reversed,
                    Reason = "Beneficiary bank returned the payment; funds returned to the payer.",
                    ChangedBy = "Settlement Service",
                    ChangedAtUtc = completedAt.AddHours(random.Next(2, 20))
                });
                tx.UpdatedAtUtc = completedAt.AddHours(2);
            }

            if (primaryException is not null)
            {
                tx.Exceptions.Add(primaryException);
            }
        }

        // ---------- Exception workflow states, assignments and notes ----------
        var workflowStatuses = new[]
        {
            ExceptionStatus.Open, ExceptionStatus.Assigned, ExceptionStatus.Investigating,
            ExceptionStatus.PendingApproval, ExceptionStatus.Resolved, ExceptionStatus.Rejected
        };

        for (var i = 0; i < exceptions.Count; i++)
        {
            var exception = exceptions[i];
            if (exception.Status == ExceptionStatus.Resolved)
            {
                continue; // already resolved in the completed-payment review scenario
            }

            var status = workflowStatuses[i % workflowStatuses.Length];
            var tx = exception.Transaction!;

            if (status == ExceptionStatus.Open)
            {
                // keep unassigned and open
            }
            else if (status == ExceptionStatus.Assigned)
            {
                exception.Status = ExceptionStatus.Assigned;
                exception.AssignedAnalystId = analyst.Id;
                exception.AssignedAnalyst = analyst;
            }
            else if (status == ExceptionStatus.Investigating)
            {
                exception.Status = ExceptionStatus.Investigating;
                exception.AssignedAnalystId = analyst.Id;
                exception.AssignedAnalyst = analyst;
            }
            else if (status == ExceptionStatus.PendingApproval)
            {
                exception.Status = ExceptionStatus.PendingApproval;
                exception.AssignedAnalystId = analyst2.Id;
                exception.AssignedAnalyst = analyst2;
            }
            else if (status == ExceptionStatus.Resolved)
            {
                exception.Status = ExceptionStatus.Resolved;
                exception.AssignedAnalystId = analyst.Id;
                exception.AssignedAnalyst = analyst;
                exception.ResolutionReason = i % 2 == 0 ? "Customer confirmed correction" : "Manual reprocessing completed";
                exception.ResolutionNotes = i % 2 == 0
                    ? "Customer confirmed the corrected beneficiary details. Payment released after re-validation."
                    : "Operations team verified the payment and completed manual settlement.";
                exception.ResolvedAtUtc = exception.CreatedAtUtc.AddHours(4);
                exception.UpdatedAtUtc = exception.CreatedAtUtc.AddHours(4);
            }
            else
            {
                exception.Status = ExceptionStatus.Rejected;
                exception.AssignedAnalystId = analyst2.Id;
                exception.AssignedAnalyst = analyst2;
                exception.ResolutionReason = "False positive";
                exception.ResolutionNotes = "Investigation found no operational issue. Exception rejected as a false positive.";
                exception.UpdatedAtUtc = exception.CreatedAtUtc.AddHours(3);
            }

            if (exception.AssignedAnalystId is not null)
            {
                exception.UpdatedAtUtc = exception.UpdatedAtUtc <= exception.CreatedAtUtc
                    ? exception.CreatedAtUtc.AddMinutes(20)
                    : exception.UpdatedAtUtc;

                if (exception.Status == ExceptionStatus.Investigating || exception.Status == ExceptionStatus.PendingApproval)
                {
                    notes.Add(new ExceptionNote
                    {
                        Id = Guid.NewGuid(),
                        PaymentExceptionId = exception.Id,
                        PaymentException = exception,
                        AuthorId = exception.AssignedAnalystId,
                        AuthorName = exception.AssignedAnalyst?.FullName ?? "Operations Analyst",
                        Note = $"Checked payment {tx.ReferenceNumber} against the processor log. Root cause candidate: {exception.RootCause ?? "unknown"}.",
                        CreatedAtUtc = exception.CreatedAtUtc.AddMinutes(45)
                    });
                }

                if (exception.Status == ExceptionStatus.PendingApproval)
                {
                    notes.Add(new ExceptionNote
                    {
                        Id = Guid.NewGuid(),
                        PaymentExceptionId = exception.Id,
                        PaymentException = exception,
                        AuthorId = analyst2.Id,
                        AuthorName = analyst2.FullName,
                        Note = "Awaiting supervisor approval to release the corrected payment.",
                        CreatedAtUtc = exception.CreatedAtUtc.AddMinutes(90)
                    });
                }
            }
        }

        // ---------- Retry scenarios (consistent with the deterministic simulator) ----------
        Guid? batchId = null;
        var failedWithExceptions = exceptions
            .Where(e => e.Category == ExceptionCategory.TechnicalFailure
                        || e.Category == ExceptionCategory.ProcessingTimeout
                        || e.Category == ExceptionCategory.InsufficientFunds
                        || e.Category == ExceptionCategory.DuplicateTransaction
                        || e.Category == ExceptionCategory.InvalidBeneficiary
                        || e.Category == ExceptionCategory.ComplianceReview)
            .Where(e => e.Description.StartsWith("Payment "))
            .OrderBy(e => e.ExceptionCode)
            .ToList();

        var retryPlan = new[]
        {
            (Category: ExceptionCategory.TechnicalFailure, Attempts: 1, SucceedOn: 1, Analyst: analyst),
            (Category: ExceptionCategory.ProcessingTimeout, Attempts: 1, SucceedOn: 1, Analyst: analyst2),
            (Category: ExceptionCategory.InsufficientFunds, Attempts: 2, SucceedOn: 2, Analyst: analyst),
            (Category: ExceptionCategory.DuplicateTransaction, Attempts: 2, SucceedOn: 2, Analyst: analyst2),
            (Category: ExceptionCategory.InsufficientFunds, Attempts: 1, SucceedOn: 0, Analyst: analyst),
            (Category: ExceptionCategory.InvalidBeneficiary, Attempts: 1, SucceedOn: 0, Analyst: analyst2),
            (Category: ExceptionCategory.ComplianceReview, Attempts: 1, SucceedOn: 0, Analyst: analyst)
        };

        foreach (var plan in retryPlan)
        {
            var exception = failedWithExceptions.FirstOrDefault(e => e.Category == plan.Category && e.Transaction!.Status == PaymentStatus.Failed);
            if (exception is null)
            {
                continue;
            }

            // Also support a second InsufficientFunds scenario.
            if (plan.Category == ExceptionCategory.InsufficientFunds && plan.Attempts == 1)
            {
                exception = failedWithExceptions.FirstOrDefault(e => e.Category == plan.Category && e.Transaction!.Status == PaymentStatus.Failed && e.Id != exception.Id) ?? exception;
            }

            var tx = exception.Transaction!;
            var baseTime = tx.TransactionDateUtc.AddHours(2);
            var attemptSucceeded = false;

            for (var attemptNumber = 1; attemptNumber <= plan.Attempts; attemptNumber++)
            {
                var at = baseTime.AddMinutes(10 * attemptNumber);
                attemptSucceeded = plan.SucceedOn > 0 && attemptNumber >= plan.SucceedOn;
                var outcome = attemptSucceeded
                    ? $"Simulated retry attempt {attemptNumber} succeeded for {tx.ReferenceNumber}."
                    : $"Simulated retry attempt {attemptNumber} failed for {tx.ReferenceNumber}; the failure condition is still present.";

                retryAttempts.Add(new PaymentRetryAttempt
                {
                    Id = Guid.NewGuid(),
                    TransactionId = tx.Id,
                    Transaction = tx,
                    AttemptNumber = attemptNumber,
                    IdempotencyKey = $"seed-{tx.ReferenceNumber}-{attemptNumber}",
                    Status = attemptSucceeded ? RetryStatus.Succeeded : RetryStatus.Failed,
                    OutcomeMessage = outcome,
                    IsSimulated = true,
                    RequestedBy = plan.Analyst.FullName,
                    RequestedAtUtc = at,
                    CompletedAtUtc = at
                });

                statusHistory.Add(new TransactionStatusHistory
                {
                    Id = Guid.NewGuid(),
                    TransactionId = tx.Id,
                    Transaction = tx,
                    FromStatus = PaymentStatus.Failed,
                    ToStatus = PaymentStatus.Pending,
                    Reason = $"Simulated retry attempt {attemptNumber} started.",
                    ChangedBy = plan.Analyst.FullName,
                    ChangedAtUtc = at
                });
                statusHistory.Add(new TransactionStatusHistory
                {
                    Id = Guid.NewGuid(),
                    TransactionId = tx.Id,
                    Transaction = tx,
                    FromStatus = PaymentStatus.Pending,
                    ToStatus = attemptSucceeded ? PaymentStatus.Completed : PaymentStatus.Failed,
                    Reason = outcome,
                    ChangedBy = plan.Analyst.FullName,
                    ChangedAtUtc = at
                });

                tx.UpdatedAtUtc = at;
                if (attemptSucceeded)
                {
                    tx.Status = PaymentStatus.Completed;
                    tx.FailureReason = null;
                    tx.ProcessingReference = $"SIM-RETRY-{attemptNumber:D2}-{tx.ReferenceNumber}";
                    exception.Status = ExceptionStatus.Resolved;
                    exception.ResolutionReason = "Payment retry succeeded";
                    exception.ResolutionNotes = $"Resolved automatically after simulated retry attempt {attemptNumber} completed the payment.";
                    exception.ResolvedAtUtc = at;
                    exception.UpdatedAtUtc = at;
                }
                else
                {
                    tx.Status = PaymentStatus.Failed;
                    tx.FailureReason = $"{exception.RootCause ?? "Failure condition"} (still present after simulated retry)";
                }

                AddAudit("PaymentRetryAttempt", retryAttempts[^1].Id.ToString(),
                    attemptSucceeded ? AuditActions.PaymentRetrySucceeded : AuditActions.PaymentRetryFailed,
                    plan.Analyst.FullName, null, attemptSucceeded ? "Completed" : "Failed", outcome, at);
            }

            if (!attemptSucceeded && exception.Status is ExceptionStatus.Resolved or ExceptionStatus.Rejected or ExceptionStatus.Open)
            {
                exception.Status = ExceptionStatus.Investigating;
                exception.AssignedAnalystId = plan.Analyst.Id;
                exception.AssignedAnalyst = plan.Analyst;
                exception.UpdatedAtUtc = baseTime.AddMinutes(10 * plan.Attempts + 5);
            }
        }

        // ---------- Audit records for exceptions ----------
        foreach (var exception in exceptions)
        {
            var tx = exception.Transaction!;
            AddAudit("PaymentException", exception.Id.ToString(), AuditActions.ExceptionCreated, "system", null,
                ExceptionStatus.Open.ToString(),
                $"Exception {exception.ExceptionCode} created for payment {tx.ReferenceNumber} ({exception.Category}, {exception.Severity}).",
                exception.CreatedAtUtc);

            if (exception.AssignedAnalyst is not null)
            {
                AddAudit("PaymentException", exception.Id.ToString(), AuditActions.ExceptionAssigned, "system", "Unassigned",
                    exception.AssignedAnalyst.FullName,
                    $"Exception {exception.ExceptionCode} assigned to {exception.AssignedAnalyst.FullName}.",
                    exception.CreatedAtUtc.AddMinutes(20));
            }

            if (exception.Status is ExceptionStatus.Investigating or ExceptionStatus.PendingApproval or ExceptionStatus.Resolved or ExceptionStatus.Rejected)
            {
                AddAudit("PaymentException", exception.Id.ToString(), AuditActions.ExceptionStatusChanged, "system",
                    ExceptionStatus.Assigned.ToString(), exception.Status.ToString(),
                    $"Exception {exception.ExceptionCode} status changed to {exception.Status}.",
                    exception.CreatedAtUtc.AddMinutes(30));
            }

            if (exception.Status == ExceptionStatus.Resolved)
            {
                AddAudit("PaymentException", exception.Id.ToString(), AuditActions.ExceptionResolved,
                    exception.AssignedAnalyst?.FullName ?? "system", ExceptionStatus.Investigating.ToString(),
                    ExceptionStatus.Resolved.ToString(),
                    $"Exception {exception.ExceptionCode} resolved. Reason: {exception.ResolutionReason}.",
                    exception.ResolvedAtUtc ?? exception.UpdatedAtUtc);
            }
        }

        // ---------- Settlement records and reconciliation results ----------
        batchId = Guid.NewGuid();
        var completedTransactions = transactions
            .Where(t => t.Status == PaymentStatus.Completed)
            .OrderByDescending(t => t.TransactionDateUtc)
            .ToList();

        var settlementTime = now.AddHours(-1);
        var source = "SyntheticClearingHouse";
        var reconcileIndex = 0;

        SettlementRecord NewSettlement(Transaction tx, string extRef, decimal amount, SettlementStatus status, int row)
        {
            var record = new SettlementRecord
            {
                Id = Guid.NewGuid(),
                SettlementId = $"STL-{today:yyyyMMdd}-{row:D4}",
                ExternalReference = extRef,
                TransactionReference = tx.ReferenceNumber,
                Amount = amount,
                Currency = tx.Currency,
                SettlementDateUtc = DateTime.SpecifyKind(tx.TransactionDateUtc.Date, DateTimeKind.Utc),
                Status = status,
                SourceSystem = source,
                CreatedAtUtc = settlementTime,
                ImportBatchId = batchId.Value,
                SourceRowNumber = row + 1
            };
            settlementRecords.Add(record);
            return record;
        }

        ReconciliationResult AddResult(SettlementRecord? record, Transaction? tx, ReconciliationStatus status, decimal? settlementAmount,
            decimal? difference, string reference, string currency, string description)
        {
            reconcileIndex++;
            var result = new ReconciliationResult
            {
                Id = Guid.NewGuid(),
                ImportBatchId = batchId.Value,
                SettlementRecordId = record?.Id,
                SettlementRecord = record,
                TransactionId = tx?.Id,
                Transaction = tx,
                TransactionReference = reference,
                Status = status,
                InternalAmount = tx?.Amount,
                SettlementAmount = settlementAmount,
                AmountDifference = difference,
                Currency = currency,
                Description = description,
                CreatedAtUtc = settlementTime,
                UpdatedAtUtc = settlementTime
            };
            reconciliationResults.Add(result);
            return result;
        }

        // 8 matched records
        for (var i = 0; i < 8 && i < completedTransactions.Count; i++)
        {
            var tx = completedTransactions[i];
            var record = NewSettlement(tx, $"EXT-{today:yyyyMMdd}-{i + 1:D4}", tx.Amount, SettlementStatus.Settled, i + 1);
            AddResult(record, tx, ReconciliationStatus.Matched, record.Amount, 0m, tx.ReferenceNumber, tx.Currency,
                "Internal transaction and settlement record match on reference, amount and currency.");
        }

        // 3 amount mismatches (one already resolved)
        for (var i = 0; i < 3 && 8 + i < completedTransactions.Count; i++)
        {
            var tx = completedTransactions[8 + i];
            var difference = i == 0 ? -25.00m : i == 1 ? 75.50m : -140.00m;
            var settlementAmount = tx.Amount + difference;
            var record = NewSettlement(tx, $"EXT-{today:yyyyMMdd}-{9 + i:D4}", settlementAmount, SettlementStatus.Settled, 9 + i);
            var result = AddResult(record, tx, ReconciliationStatus.AmountMismatch, settlementAmount, difference, tx.ReferenceNumber, tx.Currency,
                $"Amount mismatch: internal {tx.Amount:0.00} {tx.Currency} vs settlement {settlementAmount:0.00} {tx.Currency}.");
            if (i == 0)
            {
                result.IsResolved = true;
                result.ResolutionNotes = "Confirmed with the clearing desk: a settlement fee of 25.00 explains the difference. Approved by operations lead.";
                result.ResolvedBy = analyst.FullName;
                result.ResolvedAtUtc = settlementTime.AddMinutes(35);
                result.UpdatedAtUtc = settlementTime.AddMinutes(35);
            }
        }

        // 2 missing internal transactions
        for (var i = 0; i < 2; i++)
        {
            var reference = $"PAY-GHOST-{i + 1:D4}";
            var record = new SettlementRecord
            {
                Id = Guid.NewGuid(),
                SettlementId = $"STL-{today:yyyyMMdd}-{12 + i:D4}",
                ExternalReference = $"EXT-{today:yyyyMMdd}-{12 + i:D4}",
                TransactionReference = reference,
                Amount = i == 0 ? 899.00m : 1540.50m,
                Currency = "USD",
                SettlementDateUtc = DateTime.SpecifyKind(completedTransactions[0].TransactionDateUtc.Date, DateTimeKind.Utc),
                Status = SettlementStatus.Settled,
                SourceSystem = source,
                CreatedAtUtc = settlementTime,
                ImportBatchId = batchId.Value,
                SourceRowNumber = 12 + i
            };
            settlementRecords.Add(record);
            AddResult(record, null, ReconciliationStatus.MissingInternalTransaction, record.Amount, null, reference, "USD",
                $"No internal transaction matches reference '{reference}'.");
        }

        // 1 duplicate settlement reference (two records, both pending review)
        if (completedTransactions.Count > 11)
        {
            var duplicateTx = completedTransactions[11];
            var duplicateRef = $"EXT-DUP-{today:yyyyMMdd}-0001";
            for (var i = 0; i < 2; i++)
            {
                var record = NewSettlement(duplicateTx, duplicateRef, duplicateTx.Amount, SettlementStatus.Settled, 14 + i);
                AddResult(record, duplicateTx, ReconciliationStatus.PendingReview, record.Amount, 0m, duplicateTx.ReferenceNumber, duplicateTx.Currency,
                    $"Duplicate settlement reference '{duplicateRef}' detected (file row {record.SourceRowNumber}). Manual verification is required.");
            }
        }

        // 4 missing settlement records
        for (var i = 0; i < 4 && 12 + i < completedTransactions.Count; i++)
        {
            var tx = completedTransactions[12 + i];
            AddResult(null, tx, ReconciliationStatus.MissingSettlementRecord, null, null, tx.ReferenceNumber, tx.Currency,
                $"No settlement record was found for completed payment {tx.ReferenceNumber} dated {tx.TransactionDateUtc:yyyy-MM-dd}.");
        }

        AddAudit("SettlementImport", batchId.Value.ToString(), AuditActions.SettlementImport, analyst.FullName, null,
            settlementRecords.Count.ToString(), $"Settlement CSV 'seed-settlement-records.csv' imported: {settlementRecords.Count} settlement records. Batch {batchId}.", settlementTime);
        AddAudit("ReconciliationBatch", batchId.Value.ToString(), AuditActions.ReconciliationCompleted, analyst.FullName, null,
            reconciliationResults.Count(r => r.Status != ReconciliationStatus.Matched).ToString(),
            $"Reconciliation completed for batch {batchId}: {reconciliationResults.Count(r => r.Status == ReconciliationStatus.Matched)} matched, " +
            $"{reconciliationResults.Count(r => r.Status == ReconciliationStatus.AmountMismatch)} amount mismatch, " +
            $"{reconciliationResults.Count(r => r.Status == ReconciliationStatus.MissingInternalTransaction)} missing internal transaction, " +
            $"{reconciliationResults.Count(r => r.Status == ReconciliationStatus.MissingSettlementRecord)} missing settlement record, " +
            $"{reconciliationResults.Count(r => r.Status == ReconciliationStatus.PendingReview)} pending review.",
            settlementTime.AddMinutes(2));

        // ---------- Historical authentication and user administration events ----------
        AddAudit("ApplicationUser", admin.Id, AuditActions.UserCreated, SystemUser, null, Roles.Administrator,
            "Demo administrator account created during initial seeding.", now.AddMonths(-3));
        AddAudit("ApplicationUser", analyst.Id, AuditActions.UserCreated, admin.FullName, null, Roles.OperationsAnalyst,
            "Demo operations analyst account created during initial seeding.", now.AddMonths(-3).AddMinutes(5));
        AddAudit("ApplicationUser", auditor.Id, AuditActions.UserCreated, admin.FullName, null, Roles.Auditor,
            "Demo auditor account created during initial seeding.", now.AddMonths(-3).AddMinutes(10));
        AddAudit("ApplicationUser", analyst.FullName, AuditActions.LoginSucceeded, analyst.FullName, null, null,
            "Demo user signed in successfully.", now.AddHours(-3));
        AddAudit("ApplicationUser", admin.FullName, AuditActions.LoginSucceeded, admin.FullName, null, null,
            "Demo user signed in successfully.", now.AddHours(-2));

        // Sort audit records by time so the newest seeded records are the most recent activities.
        db.Transactions.AddRange(transactions);
        db.TransactionStatusHistory.AddRange(statusHistory);
        db.PaymentExceptions.AddRange(exceptions);
        db.ExceptionNotes.AddRange(notes);
        db.PaymentRetryAttempts.AddRange(retryAttempts);
        db.SettlementRecords.AddRange(settlementRecords);
        db.ReconciliationResults.AddRange(reconciliationResults);
        db.AuditLogs.AddRange(auditLogs);

        await db.SaveChangesAsync();
        logger.LogInformation("Seeded {Transactions} transactions, {Exceptions} exceptions, {Retries} retry attempts, {Settlements} settlement records, {Results} reconciliation results and {Audits} audit records.",
            transactions.Count, exceptions.Count, retryAttempts.Count, settlementRecords.Count, reconciliationResults.Count, auditLogs.Count);
    }

    private static string PasswordOrDefault(string? configured, string fallback)
        => string.IsNullOrWhiteSpace(configured) ? fallback : configured;

    private static async Task<ApplicationUser> EnsureUserAsync(
        UserManager<ApplicationUser> userManager, string email, string password, string fullName, string role)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            user = new ApplicationUser
            {
                Id = Guid.NewGuid().ToString(),
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                FullName = fullName,
                CreatedAtUtc = DateTime.UtcNow.AddMonths(-3)
            };

            var created = await userManager.CreateAsync(user, password);
            if (!created.Succeeded)
            {
                throw new InvalidOperationException($"Could not create demo user {email}: {string.Join(" ", created.Errors.Select(e => e.Description))}");
            }
        }

        if (!await userManager.IsInRoleAsync(user, role))
        {
            await userManager.AddToRoleAsync(user, role);
        }

        return user;
    }
}
