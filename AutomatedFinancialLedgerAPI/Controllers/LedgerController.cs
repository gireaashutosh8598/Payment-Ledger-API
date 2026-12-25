using AutomatedFinancialLedgerAPI.DTOs;
using AutomatedFinancialLedgerAPI.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AutomatedFinancialLedgerAPI.Controllers;

[ApiController]
[Route("api/ledger")]
[Authorize(Policy = "UserOrAdmin")]
[Produces("application/json")]
public sealed class LedgerController : ControllerBase
{
    private readonly ILedgerService _ledgerService;
    private readonly IAccountService _accountService;
    private readonly ICurrentUserService _currentUser;

    public LedgerController(
        ILedgerService ledgerService,
        IAccountService accountService,
        ICurrentUserService currentUser)
    {
        _ledgerService = ledgerService;
        _accountService = accountService;
        _currentUser = currentUser;
    }

    [HttpGet("entries")]
    public async Task<ActionResult<IReadOnlyList<LedgerEntryResponseDto>>> GetEntries(
        [FromQuery] int? accountId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.GetRequiredUserId(User);
        var isAdmin = _currentUser.IsAdmin(User);

        if (accountId.HasValue)
        {
            var account = await _accountService.GetAsync(accountId.Value, userId, isAdmin, cancellationToken);
            if (account is null)
                return NotFound();

            return Ok(await _ledgerService.GetEntriesAsync(
                new[] { accountId.Value }, page, pageSize, cancellationToken));
        }

        IReadOnlyCollection<int>? visibleAccountIds = null;
        if (!isAdmin)
        {
            var visibleAccounts = await _accountService.GetVisibleAccountsAsync(userId, false, cancellationToken);
            visibleAccountIds = visibleAccounts.Select(account => account.Id).ToArray();
        }

        return Ok(await _ledgerService.GetEntriesAsync(
            visibleAccountIds, page, pageSize, cancellationToken));
    }

    [HttpGet("transactions/{id:int}")]
    public async Task<ActionResult<LedgerTransactionResponseDto>> GetTransaction(
        int id,
        CancellationToken cancellationToken)
    {
        var userId = _currentUser.GetRequiredUserId(User);
        var response = await _ledgerService.GetTransactionAsync(
            id, userId, _currentUser.IsAdmin(User), cancellationToken);
        return response is null ? NotFound() : Ok(response);
    }
}
