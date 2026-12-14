using System.ComponentModel.DataAnnotations;

namespace QuickBite.Api.Common;

/// <summary>Accepts only the listed strings, ignoring case. Null is valid (use [Required] to forbid it).</summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter)]
public sealed class AllowedValuesIgnoreCaseAttribute(params string[] values) : ValidationAttribute
{
    public IReadOnlyList<string> Values { get; } = values;

    public override bool IsValid(object? value) =>
        value is null || (value is string s && Values.Contains(s, StringComparer.OrdinalIgnoreCase));

    public override string FormatErrorMessage(string name) =>
        $"The {name} field must be one of: {string.Join(", ", Values)}.";
}
