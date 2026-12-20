using QuickBite.Domain.Common;
using QuickBite.Domain.Exceptions;
using QuickBite.Domain.Menu;
using QuickBite.Domain.Orders.Events;
using QuickBite.Domain.Restaurants;
using QuickBite.Domain.SharedKernel;

namespace QuickBite.Domain.Orders;

/// <summary>
/// Aggregate root. An order is a financial record: after <see cref="Place"/> its amounts and the dish names/prices
/// on its lines never change. All rules about creating an order and moving it through its lifecycle live here, so
/// they can be unit-tested without a database or a web server. It refers to the customer and the restaurant by id.
/// </summary>
public class Order : AggregateRoot<int>
{
    public const int CancellationReasonMaxLength = 250;

    private readonly List<OrderItem> _items = [];

    public int CustomerId { get; private set; }
    public int RestaurantId { get; private set; }

    public OrderStatus Status { get; private set; }
    public Money Subtotal { get; private set; } = null!;
    public Money DeliveryFee { get; private set; } = null!;
    public Money Total { get; private set; } = null!;

    public DateTimeOffset PlacedAt { get; private set; }

    /// <summary>US-13 AC4: time of the last status change (equals <see cref="PlacedAt"/> until the first one).</summary>
    public DateTimeOffset StatusChangedAt { get; private set; }

    /// <summary>US-16 AC2: why the customer cancelled. Null for orders that are not cancelled, and for orders cancelled before Sprint 2 (AC4).</summary>
    public string? CancellationReason { get; private set; }

    /// <summary>US-16 AC2: when the customer cancelled. Null in the same cases as <see cref="CancellationReason"/>.</summary>
    public DateTimeOffset? CancelledAt { get; private set; }

    /// <summary>The lines of the order. Read-only: the only way to get lines is to place the order.</summary>
    public IReadOnlyCollection<OrderItem> Items => _items.AsReadOnly();

    private Order() { }

    /// <summary>
    /// Checks the business rules of US-10 and builds the order: restaurant open (AC5), every dish exists, belongs
    /// to the restaurant and is available (AC6), then snapshots names and prices (AC7) and works out the money (AC8, AC9).
    /// Throws a <see cref="BusinessRuleException"/> if a rule fails; nothing is created in that case.
    /// </summary>
    /// <param name="loadedDishes">Every dish found for the requested ids, whichever restaurant it belongs to.</param>
    public static Order Place(
        int customerId,
        Restaurant restaurant,
        IReadOnlyList<RequestedLine> lines,
        IReadOnlyCollection<Dish> loadedDishes,
        DeliveryFeePolicy deliveryFee,
        DateTimeOffset now)
    {
        if (!restaurant.IsOpen)
            throw new RestaurantClosedException(restaurant.Id, restaurant.Name);

        var dishesById = loadedDishes.ToDictionary(d => d.Id);
        var problems = new List<ProblemDish>();
        foreach (var line in lines)
        {
            if (!dishesById.TryGetValue(line.DishId, out var dish))
                problems.Add(new ProblemDish(line.DishId, null, ProblemDishReasons.NotFound));
            else if (dish.RestaurantId != restaurant.Id)
                problems.Add(new ProblemDish(dish.Id, dish.Name, ProblemDishReasons.BelongsToAnotherRestaurant));
            else if (!dish.IsAvailable)
                problems.Add(new ProblemDish(dish.Id, dish.Name, ProblemDishReasons.Unavailable));
        }

        if (problems.Count > 0)
            throw new DishesNotOrderableException(problems);

        var items = lines.Select(l => OrderItem.Snapshot(dishesById[l.DishId], l.Quantity)).ToList();
        var subtotal = items.Aggregate(Money.Zero, (sum, item) => sum + item.LineTotal);
        var fee = deliveryFee.CalculateFee(subtotal);

        var order = new Order
        {
            CustomerId = customerId,
            RestaurantId = restaurant.Id,
            Status = OrderStatus.Placed,
            Subtotal = subtotal,
            DeliveryFee = fee,
            Total = subtotal + fee,
            PlacedAt = now,
            StatusChangedAt = now
        };
        order._items.AddRange(items);
        order.Raise(new OrderPlaced(order, now));
        return order;
    }

    /// <summary>The single status an order in <paramref name="status"/> may move forward to, or null for final statuses.</summary>
    public static OrderStatus? NextStatus(OrderStatus status) => status switch
    {
        OrderStatus.Placed => OrderStatus.Preparing,
        OrderStatus.Preparing => OrderStatus.OutForDelivery,
        OrderStatus.OutForDelivery => OrderStatus.Delivered,
        _ => null
    };

    public static bool IsFinal(OrderStatus status) => status is OrderStatus.Delivered or OrderStatus.Cancelled;

    /// <summary>US-13: restaurant manager moves the order one step forward. Anything else is a conflict.</summary>
    public void AdvanceTo(OrderStatus target, DateTimeOffset now)
    {
        if (IsFinal(Status))
            throw new ConflictException(
                $"Order {Id} is {Status} and its status can no longer change.", "order_status_final");

        if (target == OrderStatus.Cancelled)
            throw new ConflictException(
                $"Order {Id} is {Status}. Orders are cancelled by the customer, and only while they are {OrderStatus.Placed}.",
                "invalid_status_transition");

        var next = NextStatus(Status)!.Value;
        if (target != next)
            throw new ConflictException(
                $"Order {Id} is {Status}; it can only move to {next}, not {target}.", "invalid_status_transition");

        var previous = Status;
        Status = target;
        StatusChangedAt = now;
        Raise(new OrderStatusChanged(this, previous, target, now));
    }

    /// <summary>
    /// US-14: the customer can cancel only until the restaurant starts preparing.
    /// US-16: and must say why (up to <see cref="CancellationReasonMaxLength"/> characters).
    /// </summary>
    public void Cancel(string reason, DateTimeOffset now)
    {
        // The API answers 400 before getting here; these guards protect the rule if the domain is used elsewhere.
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        reason = reason.Trim();
        ArgumentOutOfRangeException.ThrowIfGreaterThan(reason.Length, CancellationReasonMaxLength);

        if (Status != OrderStatus.Placed)
            throw new ConflictException(
                $"Order {Id} cannot be cancelled because it is already {Status}. Orders can only be cancelled while {OrderStatus.Placed}.",
                "order_not_cancellable");

        var previous = Status;
        Status = OrderStatus.Cancelled;
        StatusChangedAt = now;
        CancellationReason = reason;
        CancelledAt = now;
        Raise(new OrderStatusChanged(this, previous, OrderStatus.Cancelled, now));
        Raise(new OrderCancelled(this, reason, now));
    }
}
