using Microsoft.Extensions.Logging;
using QuickBite.Application.Abstractions;
using QuickBite.Domain.Orders.Events;

namespace QuickBite.Application.Orders;

// Reactions to domain events. They run after the order is committed, so the order id exists and nothing is
// logged for a change that was rolled back. Messages are structured templates, not interpolated strings.

public sealed class LogOrderPlaced(ILogger<LogOrderPlaced> logger) : IDomainEventHandler<OrderPlaced>
{
    public Task HandleAsync(OrderPlaced domainEvent, CancellationToken cancellationToken)
    {
        var order = domainEvent.Order;
        logger.LogInformation(
            "Order {OrderId} placed by customer {CustomerId} at restaurant {RestaurantId}: {DishCount} dishes, subtotal {Subtotal}, delivery fee {DeliveryFee}, total {Total}",
            order.Id, order.CustomerId, order.RestaurantId, order.Items.Count,
            order.Subtotal.Amount, order.DeliveryFee.Amount, order.Total.Amount);
        return Task.CompletedTask;
    }
}

public sealed class LogOrderStatusChanged(ILogger<LogOrderStatusChanged> logger) : IDomainEventHandler<OrderStatusChanged>
{
    public Task HandleAsync(OrderStatusChanged domainEvent, CancellationToken cancellationToken)
    {
        logger.LogInformation("Order {OrderId} status changed from {PreviousStatus} to {NewStatus}",
            domainEvent.Order.Id, domainEvent.Previous, domainEvent.Current);
        return Task.CompletedTask;
    }
}

public sealed class LogOrderCancelled(ILogger<LogOrderCancelled> logger) : IDomainEventHandler<OrderCancelled>
{
    public Task HandleAsync(OrderCancelled domainEvent, CancellationToken cancellationToken)
    {
        logger.LogInformation("Order {OrderId} cancelled by customer {CustomerId}",
            domainEvent.Order.Id, domainEvent.Order.CustomerId);
        return Task.CompletedTask;
    }
}
