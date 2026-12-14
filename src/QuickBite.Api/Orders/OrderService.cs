using Microsoft.EntityFrameworkCore;
using QuickBite.Api.Common;
using QuickBite.Api.Data;

namespace QuickBite.Api.Orders;

public sealed class OrderService(
    QuickBiteDbContext db,
    DeliveryFeeCalculator deliveryFees,
    TimeProvider clock,
    ILogger<OrderService> logger)
{
    /// <summary>US-10: check the order against the business rules, price it and save it as Placed.</summary>
    public async Task<OrderDetailsResponse> PlaceAsync(PlaceOrderRequest request, CancellationToken ct)
    {
        var customer = await db.Customers.AsNoTracking()
            .Where(c => c.Id == request.CustomerId)
            .Select(c => new { c.Id, c.FullName })
            .SingleOrDefaultAsync(ct)
            ?? throw new NotFoundException("Customer", request.CustomerId);

        var restaurant = await db.Restaurants.AsNoTracking()
            .Where(r => r.Id == request.RestaurantId)
            .Select(r => new { r.Id, r.Name, r.IsOpen })
            .SingleOrDefaultAsync(ct)
            ?? throw new NotFoundException("Restaurant", request.RestaurantId);

        if (!restaurant.IsOpen)
            throw new BusinessRuleException($"Restaurant {restaurant.Id} is closed and is not taking orders.");

        var requestedIds = request.Items.Select(line => line.DishId).ToList();
        var dishes = await db.Dishes.AsNoTracking()
            .Where(d => requestedIds.Contains(d.Id))
            .ToDictionaryAsync(d => d.Id, ct);

        var problems = request.Items
            .Select(line => (line.DishId, Reason:
                !dishes.TryGetValue(line.DishId, out var dish) ? "does not exist"
                : dish.RestaurantId != restaurant.Id ? $"is not on restaurant {restaurant.Id}'s menu"
                : !dish.IsAvailable ? "is currently unavailable"
                : null))
            .Where(p => p.Reason is not null)
            .ToList();

        if (problems.Count > 0)
        {
            throw new BusinessRuleException(
                "These dishes cannot be ordered: " + string.Join("; ", problems.Select(p => $"dish {p.DishId} {p.Reason}")) + ".",
                new Dictionary<string, object?> { ["problemDishIds"] = problems.Select(p => p.DishId).ToArray() });
        }

        // Copy each dish's name and price as they are now: later menu changes must not alter this order.
        var items = request.Items
            .Select(line => dishes[line.DishId])
            .Zip(request.Items, (dish, line) => new OrderItem
            {
                DishId = dish.Id,
                DishName = dish.Name,
                UnitPrice = dish.Price,
                Quantity = line.Quantity,
                LineTotal = dish.Price * line.Quantity,
            })
            .ToList();

        var subtotal = items.Sum(i => i.LineTotal);
        var deliveryFee = deliveryFees.FeeFor(subtotal);
        var now = clock.GetUtcNowForStorage();

        var order = new Order
        {
            CustomerId = customer.Id,
            RestaurantId = restaurant.Id,
            Status = OrderStatus.Placed,
            Items = items,
            Subtotal = subtotal,
            DeliveryFee = deliveryFee,
            Total = subtotal + deliveryFee,
            PlacedAt = now,
            StatusChangedAt = now,
        };
        db.Orders.Add(order);
        await db.SaveChangesAsync(ct);

        logger.LogInformation(
            "Order {OrderId} placed by customer {CustomerId} at restaurant {RestaurantId}, total {Total}",
            order.Id, order.CustomerId, order.RestaurantId, order.Total);

        return new OrderDetailsResponse(
            order.Id, order.Status, restaurant.Id, restaurant.Name, customer.Id, customer.FullName,
            order.PlacedAt, order.StatusChangedAt,
            items.Select(i => new OrderLineResponse(i.DishId, i.DishName, i.UnitPrice, i.Quantity, i.LineTotal)).ToList(),
            order.Subtotal, order.DeliveryFee, order.Total, CancellationReason: null, CancelledAt: null);
    }

    /// <summary>US-13: move an order one step forward and record when it happened.</summary>
    public async Task<OrderDetailsResponse> AdvanceAsync(int id, OrderStatus next, CancellationToken ct)
    {
        var order = await db.Orders.SingleOrDefaultAsync(o => o.Id == id, ct)
            ?? throw new NotFoundException("Order", id);

        return await ChangeStatusAsync(order, o => o.AdvanceTo(next, clock.GetUtcNowForStorage()), ct);
    }

    /// <summary>US-14 / US-16: the customer cancels an order that is still Placed, giving a reason.</summary>
    public async Task<OrderDetailsResponse> CancelAsync(int id, string reason, CancellationToken ct)
    {
        var order = await db.Orders.SingleOrDefaultAsync(o => o.Id == id, ct)
            ?? throw new NotFoundException("Order", id);

        return await ChangeStatusAsync(order, o => o.Cancel(reason.Trim(), clock.GetUtcNowForStorage()), ct);
    }

    private async Task<OrderDetailsResponse> ChangeStatusAsync(Order order, Action<Order> change, CancellationToken ct)
    {
        var from = order.Status;
        change(order);
        await SaveStatusChangeAsync(order, ct);

        logger.LogInformation("Order {OrderId} status changed from {From} to {To}", order.Id, from, order.Status);
        return await GetAsync(order.Id, ct);
    }

    /// <summary>
    /// Saves a status change. The order's row version (xmin) makes a simultaneous change by someone else fail
    /// here instead of silently overwriting it; that is reported as a conflict.
    /// </summary>
    private async Task SaveStatusChangeAsync(Order order, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictException($"Order {order.Id} was changed by someone else; reload and retry.");
        }
    }

    /// <summary>US-12: a customer's orders, newest first, optionally by status, one page at a time.</summary>
    public async Task<PagedResult<OrderSummaryResponse>> ListForCustomerAsync(
        int customerId, OrderHistoryQuery query, CancellationToken ct)
    {
        // An unknown customer is a 404; a known customer with no orders gets an empty page.
        if (!await db.Customers.AnyAsync(c => c.Id == customerId, ct))
            throw new NotFoundException("Customer", customerId);

        var orders = db.Orders.AsNoTracking().Where(o => o.CustomerId == customerId);
        if (query.Status is { } status)
            orders = orders.Where(o => o.Status == status);

        return await orders
            .OrderByDescending(o => o.PlacedAt)
            .ThenByDescending(o => o.Id)
            .Select(o => new OrderSummaryResponse(
                o.Id, o.Restaurant.Name, o.Items.Count, o.Total, o.Status, o.PlacedAt))
            .ToPagedResultAsync(query.Page, query.PageSize, ct);
    }

    /// <summary>
    /// US-11: an order's full details. One SQL query: the restaurant name, customer name and every line are
    /// projected together, never one query per dish. Lines come from the order's own copy of name and price.
    /// </summary>
    public async Task<OrderDetailsResponse> GetAsync(int id, CancellationToken ct) =>
        await db.Orders.AsNoTracking()
            .Where(o => o.Id == id)
            .Select(o => new OrderDetailsResponse(
                o.Id, o.Status, o.RestaurantId, o.Restaurant.Name, o.CustomerId, o.Customer.FullName,
                o.PlacedAt, o.StatusChangedAt,
                o.Items.OrderBy(i => i.Id)
                    .Select(i => new OrderLineResponse(i.DishId, i.DishName, i.UnitPrice, i.Quantity, i.LineTotal))
                    .ToList(),
                o.Subtotal, o.DeliveryFee, o.Total, o.CancellationReason, o.CancelledAt))
            .SingleOrDefaultAsync(ct)
        ?? throw new NotFoundException("Order", id);
}
