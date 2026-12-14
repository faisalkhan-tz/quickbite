using System.ComponentModel.DataAnnotations;

namespace QuickBite.Api.Common;

/// <summary>Money is accurate to 2 decimal places: rejects amounts like 99.999. Null is valid (use [Required]).</summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter)]
public sealed class TwoDecimalPlacesAttribute() : ValidationAttribute("The {0} field must have at most 2 decimal places.")
{
    public override bool IsValid(object? value) =>
        value is not decimal amount || decimal.Round(amount, 2) == amount;
}
