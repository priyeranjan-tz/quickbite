namespace QuickBite.Domain.Entities;

/// <summary>
/// US-10 AC8: the delivery fee is <paramref name="Fee"/> when the dishes cost less than
/// <paramref name="FreeDeliveryThreshold"/>, and free from the threshold upwards.
/// Both numbers come from configuration.
/// </summary>
public sealed record DeliveryFeePolicy(decimal Fee, decimal FreeDeliveryThreshold)
{
    public decimal CalculateFee(decimal subtotal) => subtotal < FreeDeliveryThreshold ? Fee : 0m;
}
