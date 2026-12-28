using BankOps360.Application.DTOs.Audit;
using BankOps360.Application.DTOs.Dashboard;
using BankOps360.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BankOps360.API.Controllers;

/// <summary>Executive dashboard metrics. All values are aggregated from database records.</summary>
[ApiController]
[Route("api/v1/dashboard")]
[Authorize(Roles = "Administrator,OperationsAnalyst,Auditor")]
[Produces("application/json")]
public class DashboardController : ControllerBase
{
    private readonly IDashboardService _dashboard;

    public DashboardController(IDashboardService dashboard)
    {
        _dashboard = dashboard;
    }

    /// <summary>Headline metrics, recent failed payments, high-priority exceptions and reconciliation summary.</summary>
    [HttpGet("summary")]
    [ProducesResponseType(typeof(DashboardSummaryDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<DashboardSummaryDto>> Summary(CancellationToken ct)
        => Ok(await _dashboard.GetSummaryAsync(ct));

    /// <summary>Daily transaction volume and value for the last N days (default 14, maximum 90), plus payment status distribution.</summary>
    [HttpGet("transaction-trends")]
    [ProducesResponseType(typeof(TransactionTrendsDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<TransactionTrendsDto>> Trends([FromQuery] int days = 14, CancellationToken ct = default)
        => Ok(await _dashboard.GetTransactionTrendsAsync(days, ct));

    /// <summary>Exception counts grouped by category, severity and status.</summary>
    [HttpGet("exception-breakdown")]
    [ProducesResponseType(typeof(ExceptionBreakdownDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ExceptionBreakdownDto>> ExceptionBreakdown(CancellationToken ct)
        => Ok(await _dashboard.GetExceptionBreakdownAsync(ct));

    /// <summary>Latest operational activities from the audit trail.</summary>
    [HttpGet("recent-activities")]
    [ProducesResponseType(typeof(IReadOnlyList<AuditLogDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AuditLogDto>>> RecentActivities([FromQuery] int count = 10, CancellationToken ct = default)
        => Ok(await _dashboard.GetRecentActivitiesAsync(count, ct));
}
