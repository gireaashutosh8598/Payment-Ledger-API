namespace AutomatedFinancialLedgerAPI.Application.Exceptions;

public sealed class InsufficientFundsException : Exception
{
    public InsufficientFundsException(string message) : base(message)
    {
    }
}
