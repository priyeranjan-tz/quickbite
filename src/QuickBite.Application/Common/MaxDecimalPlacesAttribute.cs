using System.ComponentModel.DataAnnotations;
using System.Globalization;

namespace QuickBite.Application.Common;

/// <summary>"All amounts are in INR and accurate to 2 decimal places" - reject 10.999 instead of silently rounding it.</summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter)]
public sealed class MaxDecimalPlacesAttribute(int places) : ValidationAttribute
{
    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        if (value is null)
            return ValidationResult.Success;

        var number = Convert.ToDecimal(value, CultureInfo.InvariantCulture);
        if (decimal.Round(number, places) == number)
            return ValidationResult.Success;

        var member = validationContext.MemberName ?? validationContext.DisplayName;
        return new ValidationResult($"{member} must have at most {places} decimal places.", [member]);
    }
}
