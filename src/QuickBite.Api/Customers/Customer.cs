namespace QuickBite.Api.Customers;

public sealed class Customer
{
    public int Id { get; set; }
    public required string FullName { get; set; }

    /// <summary>The email as the customer typed it (trimmed).</summary>
    public required string Email { get; set; }

    /// <summary>Lower-cased email with a unique index, so one address belongs to one customer in any case.</summary>
    public required string NormalizedEmail { get; set; }

    public required string Phone { get; set; }
    public DateTimeOffset JoinedAt { get; set; }

    public static string Normalize(string email) => email.Trim().ToLowerInvariant();
}
