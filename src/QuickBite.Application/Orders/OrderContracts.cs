using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using QuickBite.Application.Common;
using QuickBite.Domain.Entities;
using QuickBite.Domain.Enums;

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

    [Required, Range(1, OrderItem.MaxQuantity)]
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
    DateTimeOffset? CancelledAt)
{
    /// <summary>
    /// Translated into one SQL statement (orders joined to restaurant, customer and lines),
    /// so loading an order never costs a query per dish.
    /// </summary>
    public static readonly Expression<Func<Order, OrderResponse>> Projection = o => new OrderResponse(
        o.Id,
        o.Status,
        o.RestaurantId,
        o.Restaurant.Name,
        o.CustomerId,
        o.Customer.FullName,
        o.PlacedAt,
        o.StatusChangedAt,
        o.Items.OrderBy(i => i.Id)
            .Select(i => new OrderItemResponse(i.DishId, i.DishName, i.UnitPrice, i.Quantity, i.LineTotal))
            .ToList(),
        o.Subtotal,
        o.DeliveryFee,
        o.Total,
        o.CancellationReason,
        o.CancelledAt);
}

/// <summary>US-12: one row of the order history - no dish list.</summary>
public sealed record OrderSummaryResponse(
    int Id,
    string RestaurantName,
    int DishCount,
    decimal Total,
    OrderStatus Status,
    DateTimeOffset PlacedAt)
{
    public static readonly Expression<Func<Order, OrderSummaryResponse>> Projection = o => new OrderSummaryResponse(
        o.Id, o.Restaurant.Name, o.Items.Count, o.Total, o.Status, o.PlacedAt);
}
