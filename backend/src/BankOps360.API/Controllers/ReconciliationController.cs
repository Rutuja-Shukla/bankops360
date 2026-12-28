using System.Text;
using BankOps360.Application.Common;
using BankOps360.Application.DTOs.Reconciliation;
using BankOps360.Application.Interfaces;
using BankOps360.Domain.Exceptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BankOps360.API.Controllers;

/// <summary>Settlement reconciliation: CSV import, results and manual discrepancy resolution.</summary>
[ApiController]
[Route("api/v1/reconciliation")]
[Authorize]
[Produces("application/json")]
public class ReconciliationController : ControllerBase
{
    private const long MaxFileSizeBytes = 2 * 1024 * 1024;

    private readonly IReconciliationService _reconciliation;

    public ReconciliationController(IReconciliationService reconciliation)
    {
        _reconciliation = reconciliation;
    }

    /// <summary>
    /// Uploads a synthetic settlement CSV file (maximum 2 MB, 2000 records), validates it, stores the
    /// records, matches them against internal transactions and returns the reconciliation summary.
    /// Operations roles only.
    /// </summary>
    /// <remarks>
    /// Required header: SettlementId,ExternalReference,TransactionReference,Amount,Currency,SettlementDate,Status,SourceSystem.
    /// SettlementDate uses yyyy-MM-dd. Status is Settled, Pending or Returned. Use GET /api/v1/reconciliation/sample-file for a valid example.
    /// </remarks>
    [HttpPost("import")]
    [Authorize(Roles = Roles.Operations)]
    [RequestSizeLimit(2_500_000)]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(ImportResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ImportResultDto>> Import([FromForm] IFormFile? file, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
        {
            throw new Domain.Exceptions.ValidationException("A non-empty CSV file is required in the 'file' form field.");
        }

        if (file.Length > MaxFileSizeBytes)
        {
            throw new Domain.Exceptions.ValidationException("The uploaded file is larger than the 2 MB limit.");
        }

        if (!string.Equals(Path.GetExtension(file.FileName), ".csv", StringComparison.OrdinalIgnoreCase))
        {
            throw new Domain.Exceptions.ValidationException("Only .csv files are accepted.");
        }

        await using var stream = file.OpenReadStream();
        var result = await _reconciliation.ImportAsync(stream, Path.GetFileName(file.FileName), ct);
        return Ok(result);
    }

    /// <summary>Lists reconciliation results with filters for status, resolution state, import batch and search.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<ReconciliationResultDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<ReconciliationResultDto>>> GetAll([FromQuery] ReconciliationQuery query, CancellationToken ct)
        => Ok(await _reconciliation.GetResultsAsync(query, ct));

    /// <summary>Returns sample settlement CSV content built from completed transactions in the database.</summary>
    [HttpGet("sample-file")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> SampleFile(CancellationToken ct)
    {
        var csv = await _reconciliation.GenerateSampleCsvAsync(ct);
        return File(Encoding.UTF8.GetBytes(csv), "text/csv", "bankops360-sample-settlement.csv");
    }

    /// <summary>Returns one reconciliation result with the linked settlement record and internal transaction.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(ReconciliationDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ReconciliationDetailDto>> GetById(Guid id, CancellationToken ct)
        => Ok(await _reconciliation.GetByIdAsync(id, ct));

    /// <summary>Marks a reconciliation discrepancy as resolved with notes. Operations roles only.</summary>
    [HttpPost("{id:guid}/resolve")]
    [Authorize(Roles = Roles.Operations)]
    [ProducesResponseType(typeof(ReconciliationResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ReconciliationResultDto>> Resolve(Guid id, [FromBody] ResolveReconciliationRequest request, CancellationToken ct)
        => Ok(await _reconciliation.ResolveAsync(id, request, ct));
}
