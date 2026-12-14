namespace QuickBite.Api.Orders;

/// <summary>
/// One dish on an order, with the dish's name and price copied as they were when the order was placed,
/// so later menu edits never change what the customer was charged.
/// </summary>
public sealed class OrderItem
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public int DishId { get; set; }
    public required string DishName { get; set; }
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; }
    public decimal LineTotal { get; set; }
}
