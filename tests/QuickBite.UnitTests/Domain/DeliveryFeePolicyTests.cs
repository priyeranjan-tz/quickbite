using QuickBite.Domain.Orders;
using QuickBite.Domain.SharedKernel;

namespace QuickBite.UnitTests.Domain;

public class DeliveryFeePolicyTests
{
    private static decimal FeeFor(DeliveryFeePolicy policy, string subtotal)
        => policy.CalculateFee(Money.Inr(decimal.Parse(subtotal))).Amount;

    // The three worked examples from the assignment (Quick reference -> Delivery fee examples).
    [Theory]
    [InlineData("320.00", "40.00")]
    [InlineData("499.99", "40.00")]
    [InlineData("500.00", "0.00")]
    public void Default_policy_matches_the_worked_examples(string subtotal, string expectedFee)
        => Assert.Equal(decimal.Parse(expectedFee), FeeFor(TestData.DefaultFee, subtotal));

    [Theory]
    [InlineData("0.01", "40.00")]
    [InlineData("500.01", "0.00")]
    [InlineData("10000", "0.00")]
    public void Fee_applies_strictly_below_the_threshold(string subtotal, string expectedFee)
        => Assert.Equal(decimal.Parse(expectedFee), FeeFor(TestData.DefaultFee, subtotal));

    [Fact]
    public void Fee_and_threshold_come_from_configuration_not_code()
    {
        var policy = new DeliveryFeePolicy(Fee: Money.Inr(25m), FreeDeliveryThreshold: Money.Inr(300m));

        Assert.Equal(25m, FeeFor(policy, "299.99"));
        Assert.Equal(0m, FeeFor(policy, "300"));
    }
}
