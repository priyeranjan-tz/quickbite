using Microsoft.Extensions.Options;
using QuickBite.Application.Abstractions;
using QuickBite.Application.Common;
using QuickBite.Domain.Customers;
using QuickBite.Domain.Menu;
using QuickBite.Domain.Orders;
using QuickBite.Domain.Restaurants;
using QuickBite.Domain.SharedKernel;

namespace QuickBite.Application.Orders;

// "Order placed" and "status changed" are logged by event handlers (OrderLoggingHandlers.cs), not here:
// the aggregate records the fact, and the commit publishes it.

/// <summary>US-10: place an order.</summary>
public sealed class PlaceOrderHandler(
    ICustomerRepository customers,
    IRestaurantRepository restaurants,
    IDishRepository dishes,
    IOrderRepository orders,
    IOrderQueries queries,
    IUnitOfWork unitOfWork,
    IOptions<DeliveryFeeOptions> deliveryOptions,
    TimeProvider clock)
{
    public async Task<OrderResponse> HandleAsync(PlaceOrderRequest request, CancellationToken cancellationToken)
    {
        var customerId = request.CustomerId!.Value;
        var restaurantId = request.RestaurantId!.Value;

        // US-10 AC4: both must exist, otherwise 404.
        if (!await customers.ExistsAsync(customerId, cancellationToken))
            throw new NotFoundException(nameof(Customer), customerId);

        var restaurant = await restaurants.GetByIdAsync(restaurantId, cancellationToken)
            ?? throw new NotFoundException(nameof(Restaurant), restaurantId);

        var lines = request.Items.Select(i => new RequestedLine(i.DishId!.Value, Quantity.Of(i.Quantity!.Value))).ToList();

        // One query for all dishes (any restaurant), so the domain can name dishes that belong elsewhere.
        var loadedDishes = await dishes.GetByIdsAsync(lines.Select(l => l.DishId).ToList(), cancellationToken);

        // The aggregate applies every business rule; if one fails it throws and nothing is saved.
        var order = Order.Place(customerId, restaurant, lines, loadedDishes, deliveryOptions.Value.ToPolicy(), clock.GetUtcNow());

        orders.Add(order);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return await queries.GetAsync(order.Id, cancellationToken) ?? throw new NotFoundException(nameof(Order), order.Id);
    }
}

/// <summary>US-11: one order with its lines.</summary>
public sealed class GetOrderHandler(IOrderQueries queries)
{
    public async Task<OrderResponse> HandleAsync(int orderId, CancellationToken cancellationToken)
        => await queries.GetAsync(orderId, cancellationToken) ?? throw new NotFoundException(nameof(Order), orderId);
}

/// <summary>US-12: a customer's order history.</summary>
public sealed class GetOrderHistoryHandler(ICustomerRepository customers, IOrderQueries queries)
{
    public async Task<PagedResult<OrderSummaryResponse>> HandleAsync(
        int customerId, OrderHistoryQuery query, CancellationToken cancellationToken)
    {
        if (!await customers.ExistsAsync(customerId, cancellationToken))
            throw new NotFoundException(nameof(Customer), customerId);

        return await queries.GetHistoryAsync(customerId, query, cancellationToken);
    }
}

/// <summary>US-13: the restaurant moves an order one step forward.</summary>
public sealed class AdvanceOrderStatusHandler(
    IOrderRepository orders,
    IOrderQueries queries,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<OrderResponse> HandleAsync(int orderId, OrderStatus target, CancellationToken cancellationToken)
    {
        var order = await orders.GetByIdAsync(orderId, cancellationToken)
            ?? throw new NotFoundException(nameof(Order), orderId);

        order.AdvanceTo(target, clock.GetUtcNow());
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return await queries.GetAsync(orderId, cancellationToken) ?? throw new NotFoundException(nameof(Order), orderId);
    }
}

/// <summary>US-14 / US-16: the customer cancels an order, with a reason.</summary>
public sealed class CancelOrderHandler(
    IOrderRepository orders,
    IOrderQueries queries,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<OrderResponse> HandleAsync(int orderId, string reason, CancellationToken cancellationToken)
    {
        var order = await orders.GetByIdAsync(orderId, cancellationToken)
            ?? throw new NotFoundException(nameof(Order), orderId);

        order.Cancel(reason, clock.GetUtcNow());
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return await queries.GetAsync(orderId, cancellationToken) ?? throw new NotFoundException(nameof(Order), orderId);
    }
}
