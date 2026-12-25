using System.Security.Claims;

namespace AutomatedFinancialLedgerAPI.Services;

public interface ICurrentUserService
{
    string GetRequiredUserId(ClaimsPrincipal principal);
    bool IsAdmin(ClaimsPrincipal principal);
}

public sealed class CurrentUserService : ICurrentUserService
{
    public string GetRequiredUserId(ClaimsPrincipal principal)
        => principal.FindFirstValue(ClaimTypes.NameIdentifier)
           ?? throw new UnauthorizedAccessException("An authenticated user is required.");

    public bool IsAdmin(ClaimsPrincipal principal)
        => principal.IsInRole("Admin");
}
