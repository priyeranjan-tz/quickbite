using Microsoft.AspNetCore.Mvc.Testing;
using QuickBite.IntegrationTests.Infrastructure;

namespace QuickBite.IntegrationTests;

/// <summary>US-10 AC8: "The fee amount and the threshold can be changed through configuration without changing code."</summary>
[Collection(ApiCollection.Name)]
public class DeliveryFeeConfigurationTests(ApiFactory factory)
{
    [Theory]
    [InlineData("299.99", "25.00", "324.99")]   // below the configured 300 threshold -> configured fee of 25
    [InlineData("300.00", "0.00", "300.00")]    // at the threshold -> free
    public async Task Fee_and_threshold_are_read_from_configuration(string price, string expectedFee, string expectedTotal)
    {
        using var configured = factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Delivery:Fee", "25");
            builder.UseSetting("Delivery:FreeDeliveryThreshold", "300");
        });
        var api = new QuickBiteClient(configured.CreateClient());
        var restaurant = await api.NewRestaurantAsync();
        var customer = await api.NewCustomerAsync();
        var dish = await api.NewDishAsync(restaurant.Id, price: decimal.Parse(price));

        var order = await api.PlaceAsync(customer.Id, restaurant.Id, (dish.Id, 1));

        Assert.Equal((decimal.Parse(expectedFee), decimal.Parse(expectedTotal)), (order.DeliveryFee, order.Total));
    }

    [Fact]
    public async Task Without_overrides_the_defaults_are_40_and_500()
    {
        var api = new QuickBiteClient(factory.CreateApiClient());
        var restaurant = await api.NewRestaurantAsync();
        var customer = await api.NewCustomerAsync();
        var dish = await api.NewDishAsync(restaurant.Id, price: 499.99m);

        var order = await api.PlaceAsync(customer.Id, restaurant.Id, (dish.Id, 1));

        Assert.Equal((40m, 539.99m), (order.DeliveryFee, order.Total));
    }

    [Fact]
    public void Nonsense_configuration_stops_the_app_from_starting_instead_of_charging_wrong_fees()
    {
        using var broken = factory.WithWebHostBuilder(builder => builder.UseSetting("Delivery:Fee", "-5"));

        Assert.ThrowsAny<Exception>(() => broken.CreateClient());
    }
}
