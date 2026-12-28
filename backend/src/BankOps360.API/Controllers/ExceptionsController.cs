using BankOps360.Application.Common;
using BankOps360.Application.DTOs.Exceptions;
using BankOps360.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BankOps360.API.Controllers;

/// <summary>Payment exception investigation workflow.</summary>
[ApiController]
[Route("api/v1/exceptions")]
[Authorize]
[Produces("application/json")]
public class ExceptionsController : ControllerBase
{
    private readonly IExceptionManagementService _exceptions;

    public ExceptionsController(IExceptionManagementService exceptions)
    {
        _exceptions = exceptions;
    }

    /// <summary>Lists exceptions with search, filters by status, category, severity and analyst, sorting and pagination.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<ExceptionDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<ExceptionDto>>> GetAll([FromQuery] ExceptionQuery query, CancellationToken ct)
        => Ok(await _exceptions.GetExceptionsAsync(query, ct));

    /// <summary>Returns full exception detail with related transaction, notes, audit history and allowed next statuses.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(ExceptionDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ExceptionDetailDto>> GetById(Guid id, CancellationToken ct)
        => Ok(await _exceptions.GetByIdAsync(id, ct));

    /// <summary>Creates a new exception for a transaction. Operations roles only.</summary>
    [HttpPost]
    [Authorize(Roles = Roles.Operations)]
    [ProducesResponseType(typeof(ExceptionDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ExceptionDto>> Create([FromBody] CreateExceptionRequest request, CancellationToken ct)
    {
        var created = await _exceptions.CreateAsync(request, ct);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    /// <summary>Assigns an exception to an operations analyst or administrator. Operations roles only.</summary>
    [HttpPut("{id:guid}/assign")]
    [Authorize(Roles = Roles.Operations)]
    [ProducesResponseType(typeof(ExceptionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ExceptionDto>> Assign(Guid id, [FromBody] AssignExceptionRequest request, CancellationToken ct)
        => Ok(await _exceptions.AssignAsync(id, request, ct));

    /// <summary>Changes the exception status using the investigation workflow rules. Use /resolve to resolve an exception.</summary>
    [HttpPut("{id:guid}/status")]
    [Authorize(Roles = Roles.Operations)]
    [ProducesResponseType(typeof(ExceptionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ExceptionDto>> UpdateStatus(Guid id, [FromBody] UpdateExceptionStatusRequest request, CancellationToken ct)
        => Ok(await _exceptions.UpdateStatusAsync(id, request, ct));

    /// <summary>Changes the exception priority (severity). Operations roles only.</summary>
    [HttpPut("{id:guid}/severity")]
    [Authorize(Roles = Roles.Operations)]
    [ProducesResponseType(typeof(ExceptionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ExceptionDto>> UpdateSeverity(Guid id, [FromBody] UpdateExceptionSeverityRequest request, CancellationToken ct)
        => Ok(await _exceptions.UpdateSeverityAsync(id, request, ct));

    /// <summary>Adds an investigation note to an open exception. Operations roles only.</summary>
    [HttpPost("{id:guid}/notes")]
    [Authorize(Roles = Roles.Operations)]
    [ProducesResponseType(typeof(ExceptionNoteDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ExceptionNoteDto>> AddNote(Guid id, [FromBody] AddExceptionNoteRequest request, CancellationToken ct)
    {
        var note = await _exceptions.AddNoteAsync(id, request, ct);
        return StatusCode(StatusCodes.Status201Created, note);
    }

    /// <summary>Resolves an exception with a mandatory resolution reason and notes. Operations roles only.</summary>
    [HttpPost("{id:guid}/resolve")]
    [Authorize(Roles = Roles.Operations)]
    [ProducesResponseType(typeof(ExceptionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ExceptionDto>> Resolve(Guid id, [FromBody] ResolveExceptionRequest request, CancellationToken ct)
        => Ok(await _exceptions.ResolveAsync(id, request, ct));
}
