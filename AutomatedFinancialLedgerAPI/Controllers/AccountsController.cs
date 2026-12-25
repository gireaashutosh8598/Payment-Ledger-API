using AutomatedFinancialLedgerAPI.DTOs;
using AutomatedFinancialLedgerAPI.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AutomatedFinancialLedgerAPI.Controllers;

[ApiController]
[Route("api/accounts")]
[Authorize(Policy = "UserOrAdmin")]
[Produces("application/json")]
public sealed class AccountsController : ControllerBase
{
    private readonly IAccountService _accountService;
    private readonly ICurrentUserService _currentUser;

    public AccountsController(IAccountService accountService, ICurrentUserService currentUser)
    {
        _accountService = accountService;
        _currentUser = currentUser;
    }

    [HttpPost]
    [Authorize(Policy = "AdminOnly")]
    [ProducesResponseType(typeof(AccountResponseDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<AccountResponseDto>> Create(
        CreateAccountDto request,
        CancellationToken cancellationToken)
    {
        var userId = _currentUser.GetRequiredUserId(User);
        var response = await _accountService.CreateAsync(request, userId, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = response.Id }, response);
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<AccountResponseDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AccountResponseDto>>> GetAll(CancellationToken cancellationToken)
    {
        var userId = _currentUser.GetRequiredUserId(User);
        var response = await _accountService.GetVisibleAccountsAsync(
            userId, _currentUser.IsAdmin(User), cancellationToken);
        return Ok(response);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<AccountResponseDto>> GetById(int id, CancellationToken cancellationToken)
    {
        var userId = _currentUser.GetRequiredUserId(User);
        var response = await _accountService.GetAsync(
            id, userId, _currentUser.IsAdmin(User), cancellationToken);
        return response is null ? NotFound() : Ok(response);
    }

    [HttpGet("{id:int}/balance")]
    public async Task<ActionResult<AccountBalanceResponseDto>> GetBalance(int id, CancellationToken cancellationToken)
    {
        var userId = _currentUser.GetRequiredUserId(User);
        var response = await _accountService.GetBalanceAsync(
            id, userId, _currentUser.IsAdmin(User), cancellationToken);
        return response is null ? NotFound() : Ok(response);
    }

    [HttpGet("{id:int}/transactions")]
    public async Task<ActionResult<IReadOnlyList<AccountTransactionDto>>> GetTransactions(
        int id,
        CancellationToken cancellationToken)
    {
        var userId = _currentUser.GetRequiredUserId(User);
        var response = await _accountService.GetTransactionsAsync(
            id, userId, _currentUser.IsAdmin(User), cancellationToken);
        return response is null ? NotFound() : Ok(response);
    }

    [HttpPost("{id:int}/deactivate")]
    [Authorize(Policy = "AdminOnly")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Deactivate(int id, CancellationToken cancellationToken)
    {
        await _accountService.DeactivateAsync(id, cancellationToken);
        return NoContent();
    }
}
