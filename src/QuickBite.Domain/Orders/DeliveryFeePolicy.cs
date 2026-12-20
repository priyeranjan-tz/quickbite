using QuickBite.Domain.SharedKernel;

namespace QuickBite.Domain.Orders;

/// <summary>
/// US-10 AC8: the delivery fee is <paramref name="Fee"/> when the dishes cost less than
/// <paramref name="FreeDeliveryThreshold"/>, and free from the threshold upwards.
/// Both numbers come from configuration.
/// </summary>
public sealed record DeliveryFeePolicy(Money Fee, Money FreeDeliveryThreshold)
{
    public Money CalculateFee(Money subtotal) => subtotal < FreeDeliveryThreshold ? Fee : Money.Zero;
}
