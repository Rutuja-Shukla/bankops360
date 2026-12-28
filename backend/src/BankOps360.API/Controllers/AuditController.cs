using BankOps360.Application.Common;
using BankOps360.Application.DTOs.Audit;
using BankOps360.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BankOps360.API.Controllers;

/// <summary>
/// Read-only audit trail. Audit records are append-only: this API exposes no update or delete endpoint.
/// </summary>
[ApiController]
[Route("api/v1/audit")]
[Authorize(Roles = "Administrator,Auditor")]
[Produces("application/json")]
public class AuditController : ControllerBase
{
    private readonly IAuditService _audit;

    public AuditController(IAuditService audit)
    {
        _audit = audit;
    }

    /// <summary>Search audit records by text, entity type, action and date range.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<AuditLogDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<AuditLogDto>>> Search([FromQuery] AuditQuery query, CancellationToken ct)
        => Ok(await _audit.SearchAsync(query, ct));

    /// <summary>Returns one audit record.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(AuditLogDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AuditLogDto>> GetById(Guid id, CancellationToken ct)
        => Ok(await _audit.GetByIdAsync(id, ct));
}
