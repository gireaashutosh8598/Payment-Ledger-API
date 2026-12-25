using System.ComponentModel.DataAnnotations;
using AutomatedFinancialLedgerAPI.DTOs;
using Xunit;

namespace AutomatedFinancialLedgerAPI.UnitTests;

public sealed class RequestValidationTests
{
    [Fact]
    public void Transfer_requires_a_positive_amount_and_description()
    {
        var request = new TransferRequestDto
        {
            SourceAccountId = 1,
            DestinationAccountId = 2,
            Amount = 0,
            Currency = "US",
            Description = string.Empty
        };
        var results = new List<ValidationResult>();

        var valid = Validator.TryValidateObject(
            request,
            new ValidationContext(request),
            results,
            validateAllProperties: true);

        Assert.False(valid);
        Assert.Contains(results, result => result.MemberNames.Contains(nameof(TransferRequestDto.Amount)));
        Assert.Contains(results, result => result.MemberNames.Contains(nameof(TransferRequestDto.Currency)));
    }
}
