using System.ComponentModel.DataAnnotations;
using QuickBite.Application.Common;
using QuickBite.Domain.Orders;
using QuickBite.Domain.SharedKernel;

namespace QuickBite.Application.Orders;

/// <summary>
/// "Delivery" section of appsettings.json (US-10 AC8). Change the numbers there, or override them with the
/// environment variables <c>Delivery__Fee</c> / <c>Delivery__FreeDeliveryThreshold</c>, without touching code.
/// </summary>
public sealed class DeliveryFeeOptions
{
    public const string SectionName = "Delivery";

    [Range(0, 10_000), MaxDecimalPlaces(2)]
    public decimal Fee { get; set; } = 40m;

    [Range(0, 1_000_000), MaxDecimalPlaces(2)]
    public decimal FreeDeliveryThreshold { get; set; } = 500m;

    public DeliveryFeePolicy ToPolicy() => new(Money.Inr(Fee), Money.Inr(FreeDeliveryThreshold));
}
