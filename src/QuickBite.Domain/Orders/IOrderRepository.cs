namespace QuickBite.Domain.Orders;

public interface IOrderRepository
{
    /// <summary>The order with its lines loaded (an aggregate is always loaded whole), or null.</summary>
    Task<Order?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

    void Add(Order order);
}
