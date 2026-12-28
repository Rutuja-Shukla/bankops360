using BankOps360.Application.Common;
using BankOps360.Application.DTOs.Exceptions;
using BankOps360.Application.DTOs.Transactions;
using BankOps360.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BankOps360.API.Controllers;

/// <summary>Payment transactions, lifecycle history and simulated retry operations.</summary>
[ApiController]
[Route("api/v1/transactions")]
[Authorize]
[Produces("application/json")]
public class TransactionsController : ControllerBase
{
    private readonly ITransactionService _transactions;
    private readonly IPaymentRetryService _retries;

    public TransactionsController(ITransactionService transactions, IPaymentRetryService retries)
    {
        _transactions = transactions;
        _retries = retries;
    }

    /// <summary>Lists transactions with server-side search, filtering, sorting and pagination.</summary>
    /// <remarks>
    /// Example: GET /api/v1/transactions?page=1&amp;pageSize=20&amp;status=Failed&amp;paymentType=DomesticTransfer&amp;sortBy=amount&amp;sortOrder=desc
    /// </remarks>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<TransactionDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<TransactionDto>>> GetAll([FromQuery] TransactionQuery query, CancellationToken ct)
        => Ok(await _transactions.GetTransactionsAsync(query, ct));

    /// <summary>Returns full transaction detail with lifecycle history, exceptions and retry attempts.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(TransactionDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TransactionDetailDto>> GetById(Guid id, CancellationToken ct)
        => Ok(await _transactions.GetByIdAsync(id, ct));

    /// <summary>Returns the transaction lifecycle (status history) timeline.</summary>
    [HttpGet("{id:guid}/history")]
    [ProducesResponseType(typeof(IReadOnlyList<TransactionHistoryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<TransactionHistoryDto>>> GetHistory(Guid id, CancellationToken ct)
        => Ok(await _transactions.GetHistoryAsync(id, ct));

    /// <summary>Returns the exceptions linked to a transaction.</summary>
    [HttpGet("{id:guid}/exceptions")]
    [ProducesResponseType(typeof(IReadOnlyList<ExceptionSummaryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<ExceptionSummaryDto>>> GetExceptions(Guid id, CancellationToken ct)
        => Ok(await _transactions.GetExceptionsAsync(id, ct));

    /// <summary>Runs a SIMULATED retry for an eligible failed payment. No real payment is initiated.</summary>
    /// <remarks>
    /// Requires the Idempotency-Key header (a unique value per retry action, maximum 100 characters).
    /// Repeating the request with the same key returns the original result without creating a new attempt.
    /// Only failed payments with fewer than 3 existing attempts are eligible.
    /// </remarks>
    [HttpPost("{id:guid}/retry")]
    [Authorize(Roles = Roles.Operations)]
    [EnableRateLimiting("sensitive")]
    [ProducesResponseType(typeof(RetryResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RetryResultDto>> Retry(Guid id, [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey, CancellationToken ct)
        => Ok(await _retries.RetryAsync(id, idempotencyKey ?? string.Empty, ct));

    /// <summary>Returns the retry attempts recorded for a transaction.</summary>
    [HttpGet("{id:guid}/retry-history")]
    [ProducesResponseType(typeof(IReadOnlyList<RetryAttemptDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<RetryAttemptDto>>> GetRetryHistory(Guid id, CancellationToken ct)
        => Ok(await _retries.GetRetryHistoryAsync(id, ct));
}

/// <summary>Cross-transaction view of simulated retry attempts.</summary>
[ApiController]
[Route("api/v1/payment-retries")]
[Authorize]
[Produces("application/json")]
public class PaymentRetriesController : ControllerBase
{
    private readonly IPaymentRetryService _retries;

    public PaymentRetriesController(IPaymentRetryService retries)
    {
        _retries = retries;
    }

    /// <summary>Lists all recorded retry attempts with optional status filter, search and pagination.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<RetryAttemptDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<RetryAttemptDto>>> GetAll([FromQuery] RetryQuery query, CancellationToken ct)
        => Ok(await _retries.GetRetriesAsync(query, ct));
}
