namespace QuickBite.Domain.Orders;

/// <summary>Figure 3: Placed -> Preparing -> OutForDelivery -> Delivered, with Cancelled reachable only from Placed.</summary>
public enum OrderStatus
{
    Placed = 1,
    Preparing = 2,
    OutForDelivery = 3,
    Delivered = 4,
    Cancelled = 5
}
