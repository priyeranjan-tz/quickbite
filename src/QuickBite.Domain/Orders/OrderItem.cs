using QuickBite.Domain.Common;
using QuickBite.Domain.Menu;
using QuickBite.Domain.SharedKernel;

namespace QuickBite.Domain.Orders;

/// <summary>
/// One line of an order; only reachable through its <see cref="Order"/>. <see cref="DishName"/> and
/// <see cref="UnitPrice"/> are copies taken at the moment of ordering, so later menu edits never change what the
/// customer was charged (US-06 AC2, US-10 AC7).
/// </summary>
public class OrderItem : Entity<int>
{
    public int OrderId { get; private set; }

    /// <summary>Reference to the live dish, by id. Dishes are never deleted, so this always resolves.</summary>
    public int DishId { get; private set; }

    public string DishName { get; private set; } = null!;
    public Money UnitPrice { get; private set; } = null!;
    public Quantity Quantity { get; private set; } = null!;
    public Money LineTotal { get; private set; } = null!;

    private OrderItem() { }

    internal static OrderItem Snapshot(Dish dish, Quantity quantity) => new()
    {
        DishId = dish.Id,
        DishName = dish.Name,
        UnitPrice = dish.Price,
        Quantity = quantity,
        LineTotal = dish.Price * quantity
    };
}
