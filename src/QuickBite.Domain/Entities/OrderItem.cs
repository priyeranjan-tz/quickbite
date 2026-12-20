namespace QuickBite.Domain.Entities;

/// <summary>
/// One line of an order. <see cref="DishName"/> and <see cref="UnitPrice"/> are copies taken at the moment of
/// ordering, so later menu edits never change what the customer was charged (US-06 AC2, US-10 AC7).
/// </summary>
public class OrderItem
{
    public const int MaxQuantity = 10;

    public int Id { get; private set; }
    public int OrderId { get; private set; }

    /// <summary>Reference to the live dish. Dishes are never deleted, so this always resolves.</summary>
    public int DishId { get; private set; }

    public string DishName { get; private set; } = null!;
    public decimal UnitPrice { get; private set; }
    public int Quantity { get; private set; }
    public decimal LineTotal { get; private set; }

    private OrderItem() { }

    internal static OrderItem Snapshot(Dish dish, int quantity) => new()
    {
        DishId = dish.Id,
        DishName = dish.Name,
        UnitPrice = dish.Price,
        Quantity = quantity,
        LineTotal = dish.Price * quantity
    };
}
