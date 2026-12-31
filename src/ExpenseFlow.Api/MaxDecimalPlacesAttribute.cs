using System.ComponentModel.DataAnnotations;

namespace ExpenseFlow.Api;

[AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter)]
public class MaxDecimalPlacesAttribute(int places)
    : ValidationAttribute($"The field {{0}} can have at most {places} decimal places.")
{
    public override bool IsValid(object? value) =>
        value is not decimal number || decimal.Round(number, places) == number;
}
