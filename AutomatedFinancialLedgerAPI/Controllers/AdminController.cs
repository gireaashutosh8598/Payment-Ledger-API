using AutomatedFinancialLedgerAPI.DTOs;
using AutomatedFinancialLedgerAPI.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AutomatedFinancialLedgerAPI.Controllers;

[ApiController]
[Route("api/admin")]
[Authorize(Policy = "AdminOnly")]
[Produces("application/json")]
public sealed class AdminController : ControllerBase
{
    private readonly ICurrentUserService _currentUser;
    private readonly IReconciliationService _reconciliationService;
    private readonly IAnomalyDetectionService _anomalyDetectionService;

    public AdminController(
        ICurrentUserService currentUser,
        IReconciliationService reconciliationService,
        IAnomalyDetectionService anomalyDetectionService)
    {
        _currentUser = currentUser;
        _reconciliationService = reconciliationService;
        _anomalyDetectionService = anomalyDetectionService;
    }

    [HttpPost("reconciliation/run")]
    public async Task<ActionResult<ReconciliationRunResponseDto>> RunReconciliation(
        CancellationToken cancellationToken)
    {
        var userId = _currentUser.GetRequiredUserId(User);
        return Ok(await _reconciliationService.RunAsync(userId, cancellationToken));
    }

    [HttpGet("reconciliation")]
    public async Task<ActionResult<IReadOnlyList<ReconciliationRunResponseDto>>> GetReconciliations(
        CancellationToken cancellationToken)
        => Ok(await _reconciliationService.GetRunsAsync(cancellationToken));

    [HttpGet("anomalies")]
    public async Task<ActionResult<IReadOnlyList<AnomalyFlagResponseDto>>> GetAnomalies(
        CancellationToken cancellationToken)
        => Ok(await _anomalyDetectionService.GetFlagsAsync(cancellationToken));
}
