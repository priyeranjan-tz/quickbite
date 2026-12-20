using QuickBite.Domain.Entities;

namespace QuickBite.UnitTests.Domain;

public class DeliveryFeePolicyTests
{
    // The three worked examples from the assignment (Quick reference -> Delivery fee examples).
    [Theory]
    [InlineData("320.00", "40.00")]
    [InlineData("499.99", "40.00")]
    [InlineData("500.00", "0.00")]
    public void Default_policy_matches_the_worked_examples(string subtotal, string expectedFee)
        => Assert.Equal(decimal.Parse(expectedFee), TestData.DefaultFee.CalculateFee(decimal.Parse(subtotal)));

    [Theory]
    [InlineData("0.01", "40.00")]
    [InlineData("500.01", "0.00")]
    [InlineData("10000", "0.00")]
    public void Fee_applies_strictly_below_the_threshold(string subtotal, string expectedFee)
        => Assert.Equal(decimal.Parse(expectedFee), TestData.DefaultFee.CalculateFee(decimal.Parse(subtotal)));

    [Fact]
    public void Fee_and_threshold_come_from_configuration_not_code()
    {
        var policy = new DeliveryFeePolicy(Fee: 25m, FreeDeliveryThreshold: 300m);

        Assert.Equal(25m, policy.CalculateFee(299.99m));
        Assert.Equal(0m, policy.CalculateFee(300m));
    }
}
