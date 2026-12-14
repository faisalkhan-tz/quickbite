namespace QuickBite.Api.Restaurants;

public sealed class Restaurant
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string City { get; set; }
    public bool IsOpen { get; set; }
    public DateTimeOffset JoinedAt { get; set; }
}
