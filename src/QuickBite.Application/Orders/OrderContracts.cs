using System.ComponentModel.DataAnnotations;
using QuickBite.Application.Common;
using QuickBite.Domain.Orders;
using QuickBite.Domain.SharedKernel;

namespace QuickBite.Application.Orders;

/// <summary>US-10 AC3: the same dish must not appear twice in one order.</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class NoDuplicateDishesAttribute : ValidationAttribute
{
    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        if (value is not IEnumerable<OrderItemRequest> items)
            return ValidationResult.Success;

        var duplicates = items
            .Where(i => i.DishId.HasValue)
            .GroupBy(i => i.DishId!.Value)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();

        return duplicates.Count == 0
            ? ValidationResult.Success
            : new ValidationResult(
                $"A dish can appear only once in an order; increase its quantity instead. Repeated dish ids: {string.Join(", ", duplicates)}.",
                [validationContext.MemberName ?? "Items"]);
    }
}

public sealed class OrderItemRequest
{
    [Required, Range(1, int.MaxValue)]
    public int? DishId { get; init; }

    [Required, Range(Domain.SharedKernel.Quantity.Min, Domain.SharedKernel.Quantity.Max)]
    public int? Quantity { get; init; }
}

public sealed class PlaceOrderRequest
{
    [Required, Range(1, int.MaxValue)]
    public int? CustomerId { get; init; }

    [Required, Range(1, int.MaxValue)]
    public int? RestaurantId { get; init; }

    [MinLength(1, ErrorMessage = "An order needs at least 1 dish."),
     MaxLength(MaxDishes, ErrorMessage = "An order can have at most 20 different dishes."),
     NoDuplicateDishes]
    public List<OrderItemRequest> Items { get; init; } = [];

    public const int MaxDishes = 20;
}

public sealed class UpdateOrderStatusRequest
{
    [Required, EnumDataType(typeof(OrderStatus))]
    public OrderStatus? Status { get; init; }
}

/// <summary>US-16 AC1: cancelling now requires a reason of up to 250 characters.</summary>
public sealed class CancelOrderRequest
{
    [Required, StringLength(Order.CancellationReasonMaxLength)]
    public string Reason { get; init; } = "";
}

public sealed class OrderHistoryQuery : PagedQuery
{
    [EnumDataType(typeof(OrderStatus))]
    public OrderStatus? Status { get; init; }
}

public sealed record OrderItemResponse(int DishId, string DishName, decimal UnitPrice, int Quantity, decimal LineTotal);

/// <summary>US-11: everything about one order, including the price snapshot of every line.</summary>
public sealed record OrderResponse(
    int Id,
    OrderStatus Status,
    int RestaurantId,
    string RestaurantName,
    int CustomerId,
    string CustomerName,
    DateTimeOffset PlacedAt,
    DateTimeOffset StatusChangedAt,
    List<OrderItemResponse> Items,
    decimal Subtotal,
    decimal DeliveryFee,
    decimal Total,
    string? CancellationReason,
    DateTimeOffset? CancelledAt);

/// <summary>US-12: one row of the order history - no dish list.</summary>
public sealed record OrderSummaryResponse(
    int Id,
    string RestaurantName,
    int DishCount,
    decimal Total,
    OrderStatus Status,
    DateTimeOffset PlacedAt);

/// <summary>Read side of the order use cases. Implemented in Infrastructure.</summary>
public interface IOrderQueries
{
    /// <summary>One order with all its lines, or null. The implementation reads it in a single SQL statement.</summary>
    Task<OrderResponse?> GetAsync(int orderId, CancellationToken cancellationToken);

    /// <summary>A customer's orders, newest first (US-12).</summary>
    Task<PagedResult<OrderSummaryResponse>> GetHistoryAsync(int customerId, OrderHistoryQuery query, CancellationToken cancellationToken);
}
