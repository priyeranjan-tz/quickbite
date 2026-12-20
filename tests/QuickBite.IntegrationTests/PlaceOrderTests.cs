using System.Net;
using System.Text.Json;
using QuickBite.Application.Common;
using QuickBite.Application.Orders;
using QuickBite.Domain.Menu;
using QuickBite.Domain.Orders;
using QuickBite.IntegrationTests.Infrastructure;

namespace QuickBite.IntegrationTests;

/// <summary>US-10 and US-11.</summary>
[Collection(ApiCollection.Name)]
public class PlaceOrderTests
{
    private readonly ApiFactory _factory;
    private readonly QuickBiteClient _api;

    public PlaceOrderTests(ApiFactory factory)
    {
        _factory = factory;
        _api = new QuickBiteClient(factory.CreateApiClient());
    }

    private async Task<int> HistoryCountAsync(int customerId)
        => (await _api.GetAsync<PagedResult<OrderSummaryResponse>>($"/api/customers/{customerId}/orders")).TotalCount;

    // ---------------- happy path, AC1 / AC7 / AC9 / AC10
    [Fact]
    public async Task Placing_an_order_snapshots_every_line_and_works_out_the_money()
    {
        var s = await _api.NewScenarioAsync();   // Paneer Tikka 280.00, Masala Chai 20.00
        var before = DateTimeOffset.UtcNow.AddMinutes(-1);

        var response = await _api.PlaceRawAsync(s.Customer.Id, s.Restaurant.Id, (s.Tikka.Id, 1), (s.Chai.Id, 2));

        var order = await QuickBiteClient.Ok<OrderResponse>(response, HttpStatusCode.Created);
        Assert.EndsWith($"/api/orders/{order.Id}", response.Headers.Location!.AbsolutePath);
        Assert.Equal(OrderStatus.Placed, order.Status);                         // AC10
        Assert.True(order.PlacedAt > before);                                    // AC10
        Assert.Equal(s.Restaurant.Name, order.RestaurantName);
        Assert.Equal(s.Customer.FullName, order.CustomerName);
        Assert.Collection(order.Items,
            l => Assert.Equal((s.Tikka.Id, "Paneer Tikka", 280m, 1, 280m), (l.DishId, l.DishName, l.UnitPrice, l.Quantity, l.LineTotal)),
            l => Assert.Equal((s.Chai.Id, "Masala Chai", 20m, 2, 40m), (l.DishId, l.DishName, l.UnitPrice, l.Quantity, l.LineTotal)));
        Assert.Equal((320m, 40m, 360m), (order.Subtotal, order.DeliveryFee, order.Total));   // AC9, assignment example
    }

    // ---------------- AC8: the three worked examples
    [Theory]
    [InlineData("320.00", "40.00", "360.00")]
    [InlineData("499.99", "40.00", "539.99")]
    [InlineData("500.00", "0.00", "500.00")]
    public async Task Delivery_fee_examples_from_the_assignment(string price, string fee, string total)
    {
        var restaurant = await _api.NewRestaurantAsync();
        var customer = await _api.NewCustomerAsync();
        var dish = await _api.NewDishAsync(restaurant.Id, price: decimal.Parse(price));

        var order = await _api.PlaceAsync(customer.Id, restaurant.Id, (dish.Id, 1));

        Assert.Equal((decimal.Parse(price), decimal.Parse(fee), decimal.Parse(total)), (order.Subtotal, order.DeliveryFee, order.Total));
    }

    [Fact]
    public async Task Fee_is_decided_by_the_whole_subtotal_not_by_a_single_line()
    {
        var restaurant = await _api.NewRestaurantAsync();
        var customer = await _api.NewCustomerAsync();
        var a = await _api.NewDishAsync(restaurant.Id, price: 249.99m);
        var b = await _api.NewDishAsync(restaurant.Id, price: 250.01m);

        var order = await _api.PlaceAsync(customer.Id, restaurant.Id, (a.Id, 1), (b.Id, 1));   // exactly 500.00

        Assert.Equal((500.00m, 0m, 500.00m), (order.Subtotal, order.DeliveryFee, order.Total));
    }

    [Fact]
    public async Task Money_is_exact_to_two_decimals_even_with_awkward_prices()
    {
        var restaurant = await _api.NewRestaurantAsync();
        var customer = await _api.NewCustomerAsync();
        var dish = await _api.NewDishAsync(restaurant.Id, price: 33.33m);

        var order = await _api.PlaceAsync(customer.Id, restaurant.Id, (dish.Id, 3));          // 99.99, not 99.990000001

        Assert.Equal((99.99m, 40m, 139.99m), (order.Subtotal, order.DeliveryFee, order.Total));
    }

    [Fact]
    public async Task Largest_possible_order_is_stored_correctly()
    {
        var restaurant = await _api.NewRestaurantAsync();
        var customer = await _api.NewCustomerAsync();
        var dishes = new List<(int, int)>();
        for (var i = 0; i < 20; i++)
            dishes.Add(((await _api.NewDishAsync(restaurant.Id, price: 10_000m)).Id, 10));    // 20 dishes x 10 x 10,000

        var order = await _api.PlaceAsync(customer.Id, restaurant.Id, dishes.ToArray());

        Assert.Equal(2_000_000m, order.Subtotal);
        Assert.Equal(0m, order.DeliveryFee);
        Assert.Equal(20, order.Items.Count);
    }

    // ---------------- AC2 / AC3 : 400s
    [Fact]
    public async Task Quantity_limits_are_1_to_10()
    {
        var s = await _api.NewScenarioAsync();
        await QuickBiteClient.AssertStatusAsync(await _api.PlaceRawAsync(s.Customer.Id, s.Restaurant.Id, (s.Tikka.Id, 1)), HttpStatusCode.Created);
        await QuickBiteClient.AssertStatusAsync(await _api.PlaceRawAsync(s.Customer.Id, s.Restaurant.Id, (s.Tikka.Id, 10)), HttpStatusCode.Created);
        await QuickBiteClient.AssertStatusAsync(await _api.PlaceRawAsync(s.Customer.Id, s.Restaurant.Id, (s.Tikka.Id, 0)), HttpStatusCode.BadRequest);
        await QuickBiteClient.AssertStatusAsync(await _api.PlaceRawAsync(s.Customer.Id, s.Restaurant.Id, (s.Tikka.Id, 11)), HttpStatusCode.BadRequest);
        await QuickBiteClient.AssertStatusAsync(await _api.PlaceRawAsync(s.Customer.Id, s.Restaurant.Id, (s.Tikka.Id, -2)), HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task An_order_needs_between_1_and_20_different_dishes()
    {
        var restaurant = await _api.NewRestaurantAsync();
        var customer = await _api.NewCustomerAsync();
        var ids = new List<int>();
        for (var i = 0; i < 21; i++)
            ids.Add((await _api.NewDishAsync(restaurant.Id)).Id);

        await QuickBiteClient.AssertStatusAsync(await _api.PlaceRawAsync(customer.Id, restaurant.Id), HttpStatusCode.BadRequest);                       // none
        await QuickBiteClient.AssertStatusAsync(await _api.PlaceRawAsync(customer.Id, restaurant.Id, ids.Take(20).Select(i => (i, 1)).ToArray()), HttpStatusCode.Created);
        await QuickBiteClient.AssertStatusAsync(await _api.PlaceRawAsync(customer.Id, restaurant.Id, ids.Select(i => (i, 1)).ToArray()), HttpStatusCode.BadRequest);  // 21
    }

    [Fact]
    public async Task The_same_dish_twice_is_a_400_that_tells_the_customer_to_raise_the_quantity()
    {
        var s = await _api.NewScenarioAsync();

        var response = await _api.PlaceRawAsync(s.Customer.Id, s.Restaurant.Id, (s.Tikka.Id, 1), (s.Chai.Id, 1), (s.Tikka.Id, 2));

        var problem = await QuickBiteClient.ProblemAsync(response, HttpStatusCode.BadRequest);
        Assert.Contains("quantity", problem.GetProperty("errors").ToString(), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, await HistoryCountAsync(s.Customer.Id));
    }

    [Fact]
    public async Task Malformed_orders_are_a_400()
    {
        var s = await _api.NewScenarioAsync();

        await QuickBiteClient.AssertStatusAsync(await _api.PostAsync("/api/orders", new { restaurantId = s.Restaurant.Id, items = new[] { new { dishId = s.Tikka.Id, quantity = 1 } } }), HttpStatusCode.BadRequest); // no customer
        await QuickBiteClient.AssertStatusAsync(await _api.PostAsync("/api/orders", new { customerId = s.Customer.Id, items = new[] { new { dishId = s.Tikka.Id, quantity = 1 } } }), HttpStatusCode.BadRequest);  // no restaurant
        await QuickBiteClient.AssertStatusAsync(await _api.PostAsync("/api/orders", new { customerId = s.Customer.Id, restaurantId = s.Restaurant.Id }), HttpStatusCode.BadRequest);                                     // no items
        await QuickBiteClient.AssertStatusAsync(await _api.PostAsync("/api/orders", new { customerId = s.Customer.Id, restaurantId = s.Restaurant.Id, items = new[] { new { dishId = s.Tikka.Id } } }), HttpStatusCode.BadRequest); // no quantity
        await QuickBiteClient.AssertStatusAsync(await _api.PostAsync("/api/orders", new { customerId = s.Customer.Id, restaurantId = s.Restaurant.Id, items = new[] { new { quantity = 1 } } }), HttpStatusCode.BadRequest);      // no dish id
    }

    // ---------------- AC4 : 404
    [Fact]
    public async Task Unknown_customer_or_restaurant_is_a_404()
    {
        var s = await _api.NewScenarioAsync();

        Assert.Equal("not_found", await QuickBiteClient.CodeAsync(await _api.PlaceRawAsync(999999, s.Restaurant.Id, (s.Tikka.Id, 1)), HttpStatusCode.NotFound));
        Assert.Equal("not_found", await QuickBiteClient.CodeAsync(await _api.PlaceRawAsync(s.Customer.Id, 999999, (s.Tikka.Id, 1)), HttpStatusCode.NotFound));
    }

    // ---------------- AC5 : closed restaurant
    [Fact]
    public async Task A_closed_restaurant_rejects_orders_with_a_message_saying_so()
    {
        var restaurant = await _api.NewRestaurantAsync(open: false, name: "Midnight Pizzeria");
        var customer = await _api.NewCustomerAsync();
        var dish = await _api.NewDishAsync(restaurant.Id);

        var response = await _api.PlaceRawAsync(customer.Id, restaurant.Id, (dish.Id, 1));

        var problem = await QuickBiteClient.ProblemAsync(response, HttpStatusCode.UnprocessableEntity);
        Assert.Equal("restaurant_closed", problem.GetProperty("code").GetString());
        Assert.Contains("closed", problem.GetProperty("detail").GetString(), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Midnight Pizzeria", problem.GetProperty("detail").GetString());
        Assert.Equal(0, await HistoryCountAsync(customer.Id));                                    // nothing was saved
    }

    [Fact]
    public async Task Reopening_the_restaurant_makes_the_same_order_succeed()
    {
        var restaurant = await _api.NewRestaurantAsync(open: false);
        var customer = await _api.NewCustomerAsync();
        var dish = await _api.NewDishAsync(restaurant.Id);
        await QuickBiteClient.AssertStatusAsync(await _api.PlaceRawAsync(customer.Id, restaurant.Id, (dish.Id, 1)), HttpStatusCode.UnprocessableEntity);

        await _api.PatchAsync($"/api/restaurants/{restaurant.Id}/open-status", new { isOpen = true });

        await QuickBiteClient.AssertStatusAsync(await _api.PlaceRawAsync(customer.Id, restaurant.Id, (dish.Id, 1)), HttpStatusCode.Created);
    }

    // ---------------- AC6 : problem dishes
    [Fact]
    public async Task Unavailable_and_foreign_dishes_are_named_in_the_422()
    {
        var s = await _api.NewScenarioAsync();
        var soldOut = await _api.NewDishAsync(s.Restaurant.Id, "Mango Lassi", available: false);
        var otherRestaurant = await _api.NewRestaurantAsync();
        var foreign = await _api.NewDishAsync(otherRestaurant.Id, "Foreign Curry");

        var response = await _api.PlaceRawAsync(s.Customer.Id, s.Restaurant.Id,
            (s.Tikka.Id, 1), (soldOut.Id, 1), (foreign.Id, 1), (999999, 1));

        var problem = await QuickBiteClient.ProblemAsync(response, HttpStatusCode.UnprocessableEntity);
        Assert.Equal("dishes_not_orderable", problem.GetProperty("code").GetString());
        var problems = problem.GetProperty("problemDishes").EnumerateArray().ToList();
        Assert.Equal(3, problems.Count);                                                          // the good dish is not listed
        JsonElement Find(int id) => problems.Single(p => p.GetProperty("dishId").GetInt32() == id);
        Assert.Equal(("Mango Lassi", "Unavailable"), (Find(soldOut.Id).GetProperty("name").GetString(), Find(soldOut.Id).GetProperty("reason").GetString()));
        Assert.Equal(("Foreign Curry", "BelongsToAnotherRestaurant"), (Find(foreign.Id).GetProperty("name").GetString(), Find(foreign.Id).GetProperty("reason").GetString()));
        Assert.Equal("NotFound", Find(999999).GetProperty("reason").GetString());
        Assert.Equal(0, await HistoryCountAsync(s.Customer.Id));
    }

    [Fact]
    public async Task A_dish_switched_off_after_being_ordered_before_does_not_disturb_the_old_order()
    {
        var s = await _api.NewScenarioAsync();
        var order = await _api.PlaceAsync(s.Customer.Id, s.Restaurant.Id, (s.Chai.Id, 1));
        await _api.PatchAsync($"/api/restaurants/{s.Restaurant.Id}/dishes/{s.Chai.Id}/availability", new { isAvailable = false });

        await QuickBiteClient.AssertStatusAsync(await _api.PlaceRawAsync(s.Customer.Id, s.Restaurant.Id, (s.Chai.Id, 1)), HttpStatusCode.UnprocessableEntity);
        Assert.Equal("Masala Chai", (await _api.GetAsync<OrderResponse>($"/api/orders/{order.Id}")).Items.Single().DishName);
    }

    // ---------------- US-11
    [Fact]
    public async Task Viewing_an_order_shows_everything_the_customer_was_charged()
    {
        var s = await _api.NewScenarioAsync();
        var placed = await _api.PlaceAsync(s.Customer.Id, s.Restaurant.Id, (s.Tikka.Id, 2), (s.Chai.Id, 3));

        var view = await _api.GetAsync<OrderResponse>($"/api/orders/{placed.Id}");

        Assert.Equal(OrderStatus.Placed, view.Status);
        Assert.Equal(s.Restaurant.Name, view.RestaurantName);
        Assert.Equal("Asha Verma", view.CustomerName);
        Assert.Equal(placed.PlacedAt, view.PlacedAt);
        Assert.Equal(2, view.Items.Count);
        Assert.Equal((620m, 0m, 620m), (view.Subtotal, view.DeliveryFee, view.Total));           // 560 + 60
    }

    [Fact]
    public async Task Viewing_an_unknown_order_is_a_404()
        => Assert.Equal("not_found", await QuickBiteClient.CodeAsync(await _api.GetAsync("/api/orders/999999"), HttpStatusCode.NotFound));

    [Fact]
    public async Task An_order_is_loaded_with_one_database_query_however_many_dishes_it_has()
    {
        var restaurant = await _api.NewRestaurantAsync();
        var customer = await _api.NewCustomerAsync();
        var lines = new List<(int, int)>();
        for (var i = 0; i < 12; i++)
            lines.Add(((await _api.NewDishAsync(restaurant.Id)).Id, 1 + i % 3));
        var order = await _api.PlaceAsync(customer.Id, restaurant.Id, lines.ToArray());

        _factory.SqlCounter.Reset();
        var view = await _api.GetAsync<OrderResponse>($"/api/orders/{order.Id}");

        Assert.Equal(12, view.Items.Count);
        Assert.Equal(1, _factory.SqlCounter.Count);                                               // not 1 + 12
    }
}
