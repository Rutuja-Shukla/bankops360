using System.Globalization;
using System.Text;
using BankOps360.Application.Common;
using BankOps360.Application.DTOs.Reconciliation;
using BankOps360.Application.Interfaces;
using BankOps360.Application.Mappings;
using BankOps360.Domain.Entities;
using BankOps360.Domain.Enums;
using BankOps360.Domain.Exceptions;
using FluentValidation;
using ValidationException = BankOps360.Domain.Exceptions.ValidationException;
using Microsoft.EntityFrameworkCore;

namespace BankOps360.Application.Services;

/// <summary>
/// Settlement reconciliation: validates and imports synthetic settlement CSV files, stores the
/// records, matches them against internal transactions and records every discrepancy found.
/// </summary>
public class ReconciliationService : IReconciliationService
{
    public const int MaxRecordsPerImport = 2000;

    private static readonly string[] RequiredColumns =
    {
        "settlementid", "externalreference", "transactionreference", "amount",
        "currency", "settlementdate", "status", "sourcesystem"
    };

    private readonly IApplicationDbContext _db;
    private readonly IAuditService _audit;
    private readonly ICurrentUser _currentUser;
    private readonly IValidator<ResolveReconciliationRequest> _resolveValidator;

    public ReconciliationService(
        IApplicationDbContext db,
        IAuditService audit,
        ICurrentUser currentUser,
        IValidator<ResolveReconciliationRequest> resolveValidator)
    {
        _db = db;
        _audit = audit;
        _currentUser = currentUser;
        _resolveValidator = resolveValidator;
    }

    public async Task<ImportResultDto> ImportAsync(Stream csvStream, string fileName, CancellationToken ct = default)
    {
        string content;
        using (var reader = new StreamReader(csvStream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true))
        {
            content = await reader.ReadToEndAsync();
        }

        if (string.IsNullOrWhiteSpace(content))
        {
            throw new ValidationException("The uploaded CSV file is empty.");
        }

        var rows = ParseCsv(content);
        if (rows.Count < 2)
        {
            throw new ValidationException("The CSV file must contain a header row and at least one settlement record.");
        }

        var header = rows[0].Select(h => h.Trim().ToLowerInvariant()).ToList();
        var columnIndex = new Dictionary<string, int>();
        foreach (var column in RequiredColumns)
        {
            var index = header.IndexOf(column);
            if (index < 0)
            {
                throw new ValidationException(
                    $"CSV header is missing the required column '{column}'. Expected columns: SettlementId, ExternalReference, TransactionReference, Amount, Currency, SettlementDate, Status, SourceSystem.");
            }
            columnIndex[column] = index;
        }

        var dataRows = rows.Skip(1).Where(r => r.Any(c => !string.IsNullOrWhiteSpace(c))).ToList();
        if (dataRows.Count == 0)
        {
            throw new ValidationException("The CSV file contains no settlement records.");
        }

        if (dataRows.Count > MaxRecordsPerImport)
        {
            throw new ValidationException($"The CSV file contains {dataRows.Count} records. The maximum for one import is {MaxRecordsPerImport}.");
        }

        var now = DateTime.UtcNow;
        var batchId = Guid.NewGuid();
        var errors = new List<string>();
        var records = new List<SettlementRecord>();

        for (var i = 0; i < dataRows.Count; i++)
        {
            var rowNumber = i + 2; // header is row 1
            var row = dataRows[i];
            string Cell(string name)
            {
                var idx = columnIndex[name];
                return idx < row.Count ? row[idx].Trim() : string.Empty;
            }

            var settlementId = Cell("settlementid");
            var externalReference = Cell("externalreference");
            var transactionReference = Cell("transactionreference");
            var amountText = Cell("amount");
            var currency = Cell("currency").ToUpperInvariant();
            var dateText = Cell("settlementdate");
            var statusText = Cell("status");
            var sourceSystem = Cell("sourcesystem");

            if (settlementId.Length == 0 || settlementId.Length > 64) errors.Add($"Row {rowNumber}: SettlementId is required (max 64 characters).");
            if (externalReference.Length == 0 || externalReference.Length > 100) errors.Add($"Row {rowNumber}: ExternalReference is required (max 100 characters).");
            if (transactionReference.Length == 0 || transactionReference.Length > 100) errors.Add($"Row {rowNumber}: TransactionReference is required (max 100 characters).");
            if (sourceSystem.Length == 0 || sourceSystem.Length > 60) errors.Add($"Row {rowNumber}: SourceSystem is required (max 60 characters).");

            if (!decimal.TryParse(amountText, NumberStyles.Number, CultureInfo.InvariantCulture, out var amount) || amount <= 0 || amount > 1_000_000_000m)
            {
                errors.Add($"Row {rowNumber}: Amount '{amountText}' must be a positive number with a dot as decimal separator.");
            }

            if (currency.Length != 3 || !currency.All(char.IsLetter))
            {
                errors.Add($"Row {rowNumber}: Currency '{currency}' must be a 3-letter ISO code.");
            }

            if (!DateTime.TryParseExact(dateText, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var settlementDate))
            {
                errors.Add($"Row {rowNumber}: SettlementDate '{dateText}' must use the format yyyy-MM-dd.");
            }

            if (!Enum.TryParse<SettlementStatus>(statusText, true, out var settlementStatus))
            {
                errors.Add($"Row {rowNumber}: Status '{statusText}' is not valid. Use Settled, Pending or Returned.");
            }

            if (errors.Count == 0)
            {
                records.Add(new SettlementRecord
                {
                    Id = Guid.NewGuid(),
                    SettlementId = settlementId,
                    ExternalReference = externalReference,
                    TransactionReference = transactionReference,
                    Amount = amount,
                    Currency = currency,
                    SettlementDateUtc = settlementDate,
                    Status = settlementStatus,
                    SourceSystem = sourceSystem,
                    CreatedAtUtc = now,
                    ImportBatchId = batchId,
                    SourceRowNumber = rowNumber
                });
            }
        }

        if (errors.Count > 0)
        {
            var shown = string.Join(" ", errors.Take(10));
            var more = errors.Count > 10 ? $" (and {errors.Count - 10} more problems)" : string.Empty;
            throw new ValidationException($"CSV validation failed: {shown}{more}");
        }

        // Duplicate detection: repeated external references in this file or in earlier imports.
        var referencesInFile = records.Select(r => r.ExternalReference).Distinct().ToList();
        var existingReferences = await _db.SettlementRecords.AsNoTracking()
            .Where(s => referencesInFile.Contains(s.ExternalReference))
            .Select(s => s.ExternalReference)
            .ToListAsync(ct);
        var existingSet = new HashSet<string>(existingReferences, StringComparer.OrdinalIgnoreCase);
        var countsInFile = records
            .GroupBy(r => r.ExternalReference, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);

        var txReferences = records.Select(r => r.TransactionReference).Distinct().ToList();
        var transactions = await _db.Transactions
            .Where(t => txReferences.Contains(t.ReferenceNumber) || txReferences.Contains(t.TransactionId))
            .ToListAsync(ct);

        Transaction? FindTransaction(string reference) =>
            transactions.FirstOrDefault(t => string.Equals(t.ReferenceNumber, reference, StringComparison.OrdinalIgnoreCase))
            ?? transactions.FirstOrDefault(t => string.Equals(t.TransactionId, reference, StringComparison.OrdinalIgnoreCase));

        var results = new List<ReconciliationResult>();
        ReconciliationResult NewResult(SettlementRecord? record, Transaction? transaction, int excess = 0)
        {
            var r = new ReconciliationResult
            {
                Id = Guid.NewGuid(),
                ImportBatchId = batchId,
                SettlementRecordId = record?.Id,
                SettlementRecord = record,
                TransactionId = transaction?.Id,
                TransactionReference = record?.TransactionReference ?? transaction?.ReferenceNumber ?? string.Empty,
                InternalAmount = transaction?.Amount,
                SettlementAmount = record?.Amount,
                Currency = record?.Currency ?? transaction?.Currency ?? "USD",
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            };
            results.Add(r);
            return r;
        }

        foreach (var record in records)
        {
            var transaction = FindTransaction(record.TransactionReference);
            var isDuplicate = countsInFile[record.ExternalReference] > 1 || existingSet.Contains(record.ExternalReference);

            if (isDuplicate)
            {
                var r = NewResult(record, transaction);
                r.Status = ReconciliationStatus.PendingReview;
                r.AmountDifference = transaction is null ? null : record.Amount - transaction.Amount;
                r.Description = $"Duplicate settlement reference '{record.ExternalReference}' detected (file row {record.SourceRowNumber}). Manual verification is required.";
            }
            else if (transaction is null)
            {
                var r = NewResult(record, null);
                r.Status = ReconciliationStatus.MissingInternalTransaction;
                r.Description = $"No internal transaction matches reference '{record.TransactionReference}'.";
            }
            else if (transaction.Amount != record.Amount)
            {
                var r = NewResult(record, transaction);
                r.Status = ReconciliationStatus.AmountMismatch;
                r.AmountDifference = record.Amount - transaction.Amount;
                r.Description = $"Amount mismatch: internal {transaction.Amount.ToString("0.00", CultureInfo.InvariantCulture)} {transaction.Currency} vs settlement {record.Amount.ToString("0.00", CultureInfo.InvariantCulture)} {record.Currency}.";
            }
            else if (!string.Equals(transaction.Currency, record.Currency, StringComparison.OrdinalIgnoreCase))
            {
                var r = NewResult(record, transaction);
                r.Status = ReconciliationStatus.AmountMismatch;
                r.AmountDifference = record.Amount - transaction.Amount;
                r.Description = $"Currency mismatch: internal {transaction.Currency} vs settlement {record.Currency}.";
            }
            else if (transaction.Status != PaymentStatus.Completed)
            {
                var r = NewResult(record, transaction);
                r.Status = ReconciliationStatus.PendingReview;
                r.Description = $"Settlement record refers to payment {transaction.ReferenceNumber}, which is in status '{transaction.Status}' instead of Completed.";
            }
            else
            {
                var r = NewResult(record, transaction);
                r.Status = ReconciliationStatus.Matched;
                r.AmountDifference = 0m;
                r.Description = "Internal transaction and settlement record match on reference, amount and currency.";
            }
        }

        // Missing settlement records: completed internal transactions dated inside the settlement window
        // of this file that have no settlement record in this import.
        var settlementDates = records.Select(r => r.SettlementDateUtc.Date).Distinct().OrderBy(d => d).ToList();
        var windowStart = DateTime.SpecifyKind(settlementDates.First(), DateTimeKind.Utc);
        var windowEndExclusive = DateTime.SpecifyKind(settlementDates.Last().AddDays(1), DateTimeKind.Utc);
        var currencies = records.Select(r => r.Currency).Distinct().ToList();
        var reconciledTransactionIds = results.Where(r => r.TransactionId.HasValue).Select(r => r.TransactionId!.Value).ToHashSet();

        var missingCandidates = await _db.Transactions.AsNoTracking()
            .Where(t => t.Status == PaymentStatus.Completed
                        && t.TransactionDateUtc >= windowStart
                        && t.TransactionDateUtc < windowEndExclusive
                        && currencies.Contains(t.Currency))
            .ToListAsync(ct);

        foreach (var tx in missingCandidates.Where(t => !reconciledTransactionIds.Contains(t.Id)))
        {
            var r = NewResult(null, tx);
            r.Status = ReconciliationStatus.MissingSettlementRecord;
            r.Description = $"No settlement record was found for completed payment {tx.ReferenceNumber} dated {tx.TransactionDateUtc:yyyy-MM-dd}.";
        }

        _db.SettlementRecords.AddRange(records);
        _db.ReconciliationResults.AddRange(results);
        await _db.SaveChangesAsync(ct);

        var performedBy = _currentUser.DisplayName;
        await _audit.LogAsync("SettlementImport", batchId.ToString(), AuditActions.SettlementImport,
            $"Settlement CSV '{fileName}' imported: {records.Count} settlement records. Batch {batchId}.",
            performedBy, null, records.Count.ToString(CultureInfo.InvariantCulture), ct);

        var summary = $"Reconciliation completed for batch {batchId}: {results.Count(r => r.Status == ReconciliationStatus.Matched)} matched, " +
                      $"{results.Count(r => r.Status == ReconciliationStatus.AmountMismatch)} amount mismatch, " +
                      $"{results.Count(r => r.Status == ReconciliationStatus.MissingInternalTransaction)} missing internal transaction, " +
                      $"{results.Count(r => r.Status == ReconciliationStatus.MissingSettlementRecord)} missing settlement record, " +
                      $"{results.Count(r => r.Status == ReconciliationStatus.PendingReview)} pending review.";
        await _audit.LogAsync("ReconciliationBatch", batchId.ToString(), AuditActions.ReconciliationCompleted,
            summary, performedBy, null, results.Count(r => r.Status != ReconciliationStatus.Matched).ToString(CultureInfo.InvariantCulture), ct);

        return new ImportResultDto
        {
            BatchId = batchId,
            FileName = fileName,
            TotalSettlementRecords = records.Count,
            Matched = results.Count(r => r.Status == ReconciliationStatus.Matched),
            AmountMismatch = results.Count(r => r.Status == ReconciliationStatus.AmountMismatch),
            MissingInternalTransaction = results.Count(r => r.Status == ReconciliationStatus.MissingInternalTransaction),
            MissingSettlementRecord = results.Count(r => r.Status == ReconciliationStatus.MissingSettlementRecord),
            PendingReview = results.Count(r => r.Status == ReconciliationStatus.PendingReview),
            TotalDiscrepancies = results.Count(r => r.Status != ReconciliationStatus.Matched),
            ImportedAtUtc = now,
            Results = results.Select(r => r.ToDto()).ToList()
        };
    }

    public async Task<PagedResult<ReconciliationResultDto>> GetResultsAsync(ReconciliationQuery query, CancellationToken ct = default)
    {
        var q = _db.ReconciliationResults.AsNoTracking()
            .Include(r => r.SettlementRecord)
            .AsQueryable();

        if (query.Status.HasValue)
        {
            q = q.Where(r => r.Status == query.Status.Value);
        }

        if (query.IsResolved.HasValue)
        {
            q = q.Where(r => r.IsResolved == query.IsResolved.Value);
        }

        if (query.ImportBatchId.HasValue)
        {
            q = q.Where(r => r.ImportBatchId == query.ImportBatchId.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLower();
            q = q.Where(r => r.TransactionReference.ToLower().Contains(term)
                             || (r.SettlementRecord != null && r.SettlementRecord.ExternalReference.ToLower().Contains(term))
                             || (r.SettlementRecord != null && r.SettlementRecord.SettlementId.ToLower().Contains(term))
                             || r.Description.ToLower().Contains(term));
        }

        IOrderedQueryable<ReconciliationResult> ordered = string.Equals(query.SortOrder, "asc", StringComparison.OrdinalIgnoreCase)
            ? q.OrderBy(r => r.CreatedAtUtc)
            : q.OrderByDescending(r => r.CreatedAtUtc);

        var total = await ordered.CountAsync(ct);
        var items = await ordered.ThenBy(r => r.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(ct);

        return new PagedResult<ReconciliationResultDto>
        {
            Items = items.Select(r => r.ToDto()).ToList(),
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = total
        };
    }

    public async Task<ReconciliationDetailDto> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var result = await _db.ReconciliationResults.AsNoTracking()
            .Include(r => r.SettlementRecord)
            .Include(r => r.Transaction)
            .FirstOrDefaultAsync(r => r.Id == id, ct);

        if (result is null)
        {
            throw new NotFoundException($"Reconciliation result '{id}' was not found.");
        }

        return new ReconciliationDetailDto
        {
            Result = result.ToDto(),
            SettlementRecord = result.SettlementRecord?.ToDto(),
            Transaction = result.Transaction?.ToDto()
        };
    }

    public async Task<ReconciliationResultDto> ResolveAsync(Guid id, ResolveReconciliationRequest request, CancellationToken ct = default)
    {
        await _resolveValidator.ValidateRequestAsync(request, ct);

        var result = await _db.ReconciliationResults
            .Include(r => r.SettlementRecord)
            .FirstOrDefaultAsync(r => r.Id == id, ct);

        if (result is null)
        {
            throw new NotFoundException($"Reconciliation result '{id}' was not found.");
        }

        if (result.Status == ReconciliationStatus.Matched)
        {
            throw new ConflictException("Matched reconciliation results do not need manual resolution.");
        }

        if (result.IsResolved)
        {
            throw new ConflictException("This discrepancy has already been resolved.");
        }

        var now = DateTime.UtcNow;
        result.IsResolved = true;
        result.ResolutionNotes = request.ResolutionNotes.Trim();
        result.ResolvedBy = _currentUser.DisplayName;
        result.ResolvedAtUtc = now;
        result.UpdatedAtUtc = now;
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync("ReconciliationResult", result.Id.ToString(), AuditActions.ReconciliationResolved,
            $"Reconciliation discrepancy '{result.TransactionReference}' ({result.Status}) marked as resolved. Notes: {result.ResolutionNotes}",
            _currentUser.DisplayName, "Unresolved", "Resolved", ct);

        return result.ToDto();
    }

    public async Task<string> GenerateSampleCsvAsync(CancellationToken ct = default)
    {
        var transactions = await _db.Transactions.AsNoTracking()
            .Where(t => t.Status == PaymentStatus.Completed)
            .OrderByDescending(t => t.TransactionDateUtc)
            .Take(6)
            .ToListAsync(ct);

        var sb = new StringBuilder();
        sb.AppendLine("SettlementId,ExternalReference,TransactionReference,Amount,Currency,SettlementDate,Status,SourceSystem");

        var row = 1;
        foreach (var tx in transactions)
        {
            // The first row is deliberately written twice to demonstrate duplicate detection.
            sb.AppendLine(string.Join(",", new[]
            {
                $"STL-SAMPLE-{row:D3}",
                $"EXT-SAMPLE-{row:D3}",
                Csv(tx.ReferenceNumber),
                tx.Amount.ToString("0.00", CultureInfo.InvariantCulture),
                tx.Currency,
                tx.TransactionDateUtc.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                "Settled",
                "SampleClearingHouse"
            }));
            if (row == 1)
            {
                sb.AppendLine(string.Join(",", new[]
                {
                    $"STL-SAMPLE-{row:D3}",
                    $"EXT-SAMPLE-{row:D3}",
                    Csv(tx.ReferenceNumber),
                    tx.Amount.ToString("0.00", CultureInfo.InvariantCulture),
                    tx.Currency,
                    tx.TransactionDateUtc.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    "Settled",
                    "SampleClearingHouse"
                }));
            }
            row++;
        }

        if (transactions.Count > 0)
        {
            var first = transactions[0];
            // One amount mismatch for the first transaction (same reference, different external reference).
            sb.AppendLine(string.Join(",", new[]
            {
                "STL-SAMPLE-101",
                "EXT-SAMPLE-101",
                Csv(first.ReferenceNumber),
                (first.Amount + 125.50m).ToString("0.00", CultureInfo.InvariantCulture),
                first.Currency,
                first.TransactionDateUtc.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                "Settled",
                "SampleClearingHouse"
            }));

            // One settlement record with no matching internal transaction.
            sb.AppendLine(string.Join(",", new[]
            {
                "STL-SAMPLE-102",
                "EXT-SAMPLE-102",
                "PAY-DOES-NOT-EXIST-0001",
                "420.00",
                first.Currency,
                first.TransactionDateUtc.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                "Settled",
                "SampleClearingHouse"
            }));
        }

        return sb.ToString();
    }

    private static string Csv(string value)
        => value.Contains(',') || value.Contains('"') ? $"\"{value.Replace("\"", "\"\"")}\"" : value;

    /// <summary>Small RFC 4180 style parser: supports quoted values, escaped quotes, commas and CRLF/LF rows.</summary>
    public static List<List<string>> ParseCsv(string content)
    {
        var rows = new List<List<string>>();
        var currentRow = new List<string>();
        var current = new StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < content.Length; i++)
        {
            var c = content[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < content.Length && content[i + 1] == '"')
                    {
                        current.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    current.Append(c);
                }
                continue;
            }

            switch (c)
            {
                case '"':
                    inQuotes = true;
                    break;
                case ',':
                    currentRow.Add(current.ToString());
                    current.Clear();
                    break;
                case '\r':
                    break;
                case '\n':
                    currentRow.Add(current.ToString());
                    current.Clear();
                    rows.Add(currentRow);
                    currentRow = new List<string>();
                    break;
                default:
                    current.Append(c);
                    break;
            }
        }

        if (current.Length > 0 || currentRow.Count > 0)
        {
            currentRow.Add(current.ToString());
            rows.Add(currentRow);
        }

        return rows;
    }
}
