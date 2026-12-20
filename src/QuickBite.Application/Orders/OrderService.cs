using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using QuickBite.Application.Abstractions;
using QuickBite.Application.Common;
using QuickBite.Domain.Entities;
using QuickBite.Domain.Enums;
using QuickBite.Domain.Exceptions;

namespace QuickBite.Application.Orders;

public interface IOrderService
{
    Task<OrderResponse> PlaceAsync(PlaceOrderRequest request, CancellationToken ct);
    Task<OrderResponse> GetAsync(int orderId, CancellationToken ct);
    Task<PagedResult<OrderSummaryResponse>> GetHistoryAsync(int customerId, OrderHistoryQuery query, CancellationToken ct);
    Task<OrderResponse> AdvanceAsync(int orderId, OrderStatus target, CancellationToken ct);
    Task<OrderResponse> CancelAsync(int orderId, string reason, CancellationToken ct);
}

public sealed class OrderService(
    IQuickBiteDbContext db,
    IOptions<DeliveryFeeOptions> deliveryOptions,
    TimeProvider clock,
    ILogger<OrderService> logger) : IOrderService
{
    public async Task<OrderResponse> PlaceAsync(PlaceOrderRequest request, CancellationToken ct)
    {
        var customerId = request.CustomerId!.Value;
        var restaurantId = request.RestaurantId!.Value;

        // US-10 AC4: both must exist, otherwise 404.
        if (!await db.Customers.AnyAsync(c => c.Id == customerId, ct))
            throw new NotFoundException(nameof(Customer), customerId);

        var restaurant = await db.Restaurants.AsNoTracking().SingleOrDefaultAsync(r => r.Id == restaurantId, ct)
            ?? throw new NotFoundException(nameof(Restaurant), restaurantId);

        var lines = request.Items.Select(i => new RequestedLine(i.DishId!.Value, i.Quantity!.Value)).ToList();
        var dishIds = lines.Select(l => l.DishId).ToList();

        // One query for all dishes (any restaurant), so we can name dishes that belong elsewhere.
        var dishes = await db.Dishes.AsNoTracking().Where(d => dishIds.Contains(d.Id)).ToListAsync(ct);

        // The domain applies every business rule; if one fails it throws and nothing is saved.
        var order = Order.Place(customerId, restaurant, lines, dishes, deliveryOptions.Value.ToPolicy(), clock.GetUtcNow());

        db.Orders.Add(order);
        await db.SaveChangesAsync(ct);

        logger.LogInformation(
            "Order {OrderId} placed by customer {CustomerId} at restaurant {RestaurantId}: {DishCount} dishes, subtotal {Subtotal}, delivery fee {DeliveryFee}, total {Total}",
            order.Id, order.CustomerId, order.RestaurantId, order.Items.Count, order.Subtotal, order.DeliveryFee, order.Total);

        return await GetAsync(order.Id, ct);
    }

    public async Task<OrderResponse> GetAsync(int orderId, CancellationToken ct)
    {
        var order = await db.Orders.AsNoTracking()
            .Where(o => o.Id == orderId)
            .Select(OrderResponse.Projection)
            .SingleOrDefaultAsync(ct);

        return order ?? throw new NotFoundException(nameof(Order), orderId);
    }

    public async Task<PagedResult<OrderSummaryResponse>> GetHistoryAsync(int customerId, OrderHistoryQuery query, CancellationToken ct)
    {
        if (!await db.Customers.AnyAsync(c => c.Id == customerId, ct))
            throw new NotFoundException(nameof(Customer), customerId);

        var orders = db.Orders.AsNoTracking().Where(o => o.CustomerId == customerId);

        if (query.Status is { } status)
            orders = orders.Where(o => o.Status == status);

        // Newest first; Id breaks ties between orders placed at the same instant.
        return await orders
            .OrderByDescending(o => o.PlacedAt)
            .ThenByDescending(o => o.Id)
            .Select(OrderSummaryResponse.Projection)
            .ToPagedResultAsync(query, ct);
    }

    public async Task<OrderResponse> AdvanceAsync(int orderId, OrderStatus target, CancellationToken ct)
    {
        var order = await FindTrackedAsync(orderId, ct);
        var previous = order.Status;

        order.AdvanceTo(target, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);

        LogStatusChange(order, previous);
        return await GetAsync(orderId, ct);
    }

    public async Task<OrderResponse> CancelAsync(int orderId, string reason, CancellationToken ct)
    {
        var order = await FindTrackedAsync(orderId, ct);
        var previous = order.Status;

        order.Cancel(reason, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);

        LogStatusChange(order, previous);
        return await GetAsync(orderId, ct);
    }

    private async Task<Order> FindTrackedAsync(int orderId, CancellationToken ct)
        => await db.Orders.SingleOrDefaultAsync(o => o.Id == orderId, ct)
            ?? throw new NotFoundException(nameof(Order), orderId);

    private void LogStatusChange(Order order, OrderStatus previous)
        => logger.LogInformation("Order {OrderId} status changed from {PreviousStatus} to {NewStatus}",
            order.Id, previous, order.Status);
}
