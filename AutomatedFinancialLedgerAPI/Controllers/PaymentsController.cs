using AutomatedFinancialLedgerAPI.DTOs;
using AutomatedFinancialLedgerAPI.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AutomatedFinancialLedgerAPI.Controllers;

[ApiController]
[Route("api/payments")]
[Authorize(Policy = "UserOrAdmin")]
[Produces("application/json")]
public sealed class PaymentsController : ControllerBase
{
    private readonly IPaymentService _paymentService;
    private readonly ICurrentUserService _currentUser;

    public PaymentsController(IPaymentService paymentService, ICurrentUserService currentUser)
    {
        _paymentService = paymentService;
        _currentUser = currentUser;
    }

    [HttpPost("transfer")]
    [ProducesResponseType(typeof(PaymentResponseDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<PaymentResponseDto>> Transfer(
        TransferRequestDto request,
        CancellationToken cancellationToken)
    {
        var userId = _currentUser.GetRequiredUserId(User);
        var idempotencyKey = Request.Headers["Idempotency-Key"].ToString();
        var response = await _paymentService.TransferAsync(
            request,
            userId,
            _currentUser.IsAdmin(User),
            idempotencyKey,
            cancellationToken);

        return CreatedAtAction(nameof(GetById), new { id = response.Id }, response);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<PaymentResponseDto>> GetById(
        int id,
        CancellationToken cancellationToken)
    {
        var userId = _currentUser.GetRequiredUserId(User);
        var response = await _paymentService.GetAsync(
            id, userId, _currentUser.IsAdmin(User), cancellationToken);
        return response is null ? NotFound() : Ok(response);
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PaymentResponseDto>>> GetList(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.GetRequiredUserId(User);
        var response = await _paymentService.GetListAsync(
            userId, _currentUser.IsAdmin(User), page, pageSize, cancellationToken);
        return Ok(response);
    }

    [HttpPost("{id:int}/reverse")]
    [Authorize(Policy = "AdminOnly")]
    public async Task<ActionResult<PaymentResponseDto>> Reverse(
        int id,
        CancellationToken cancellationToken)
    {
        var userId = _currentUser.GetRequiredUserId(User);
        var response = await _paymentService.ReverseAsync(id, userId, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = response.Id }, response);
    }
}
