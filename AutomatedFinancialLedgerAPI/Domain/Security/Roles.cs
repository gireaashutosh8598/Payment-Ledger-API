namespace AutomatedFinancialLedgerAPI.Domain.Security;

/// <summary>
/// Application roles. Registration may create only the User role; Admin is
/// provisioned through a controlled bootstrap or an authorized workflow.
/// </summary>
public static class Roles
{
    public const string Admin = "Admin";
    public const string User = "User";

    public static readonly IReadOnlySet<string> All =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            Admin,
            User
        };
}
