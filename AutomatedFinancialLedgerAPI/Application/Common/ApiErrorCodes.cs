namespace AutomatedFinancialLedgerAPI.Application.Common;

public static class ApiErrorCodes
{
    public const string ValidationFailed = "validation_failed";
    public const string ResourceNotFound = "resource_not_found";
    public const string Conflict = "conflict";
    public const string Unauthorized = "unauthorized";
    public const string Forbidden = "forbidden";
    public const string Unexpected = "unexpected_error";
}
