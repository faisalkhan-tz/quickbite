using System.ComponentModel.DataAnnotations;

namespace QuickBite.Api.Customers;

/// <summary>US-09: sign up. All three fields are required.</summary>
public sealed record SignUpRequest(
    [Required, MaxLength(100)] string FullName,
    // [EmailAddress] alone accepts "a@b"; also require one @, no spaces and a dot in the domain.
    [Required, MaxLength(254), EmailAddress, RegularExpression(@"^\s*[^@\s]+@[^@\s]+\.[^@\s]+\s*$",
        ErrorMessage = "The Email field is not a valid e-mail address.")] string Email,
    // [0-9], not \d: \d also matches non-ASCII digits such as Arabic-Indic numerals.
    [Required, RegularExpression("^[0-9]{10}$", ErrorMessage = "The Phone field must be exactly 10 digits.")] string Phone);

public sealed record CustomerResponse(int Id, string FullName, string Email, string Phone, DateTimeOffset JoinedAt);
