using System.Net;
using QuickBite.Application.Common;
using QuickBite.Application.Menu;
using QuickBite.Application.Orders;
using QuickBite.Domain.Menu;
using QuickBite.Domain.Orders;
using QuickBite.IntegrationTests.Infrastructure;

namespace QuickBite.IntegrationTests;

/// <summary>US-05 to US-08.</summary>
[Collection(ApiCollection.Name)]
public class MenuEndpointsTests
{
    private readonly QuickBiteClient _api;

    public MenuEndpointsTests(ApiFactory factory) => _api = new QuickBiteClient(factory.CreateApiClient());

    // ---------------- US-05
    [Fact]
    public async Task Adding_a_dish_returns_201_and_it_is_available_by_default()
    {
        var restaurant = await _api.NewRestaurantAsync();

        var response = await _api.PostAsync($"/api/restaurants/{restaurant.Id}/dishes",
            new { name = "Paneer Tikka", description = "Char-grilled", price = 280.50m, category = "Starter" });

        var dish = await QuickBiteClient.Ok<DishResponse>(response, HttpStatusCode.Created);
        Assert.True(dish.IsAvailable);
        Assert.Equal(restaurant.Id, dish.RestaurantId);
        Assert.Equal(280.50m, dish.Price);
        Assert.Equal(DishCategory.Starter, dish.Category);
        Assert.Equal("Char-grilled", dish.Description);
        Assert.NotNull(response.Headers.Location);
    }

    [Fact]
    public async Task Description_is_optional()
    {
        var restaurant = await _api.NewRestaurantAsync();
        var response = await _api.PostAsync($"/api/restaurants/{restaurant.Id}/dishes", new { name = "Chai", price = 20, category = "Beverage" });

        Assert.Null((await QuickBiteClient.Ok<DishResponse>(response, HttpStatusCode.Created)).Description);
    }

    [Theory]
    [InlineData("0.01")]
    [InlineData("10000")]
    [InlineData("10000.00")]
    public async Task Prices_at_the_limits_are_accepted(string price)
    {
        var restaurant = await _api.NewRestaurantAsync();
        await QuickBiteClient.AssertStatusAsync(
            await _api.PostAsync($"/api/restaurants/{restaurant.Id}/dishes", new { name = "Edge", price = decimal.Parse(price), category = "Dessert" }),
            HttpStatusCode.Created);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("10000.01")]
    [InlineData("99.999")]
    public async Task Prices_outside_the_limits_are_a_400(string price)
    {
        var restaurant = await _api.NewRestaurantAsync();
        await QuickBiteClient.AssertStatusAsync(
            await _api.PostAsync($"/api/restaurants/{restaurant.Id}/dishes", new { name = "Bad", price = decimal.Parse(price), category = "Dessert" }),
            HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Other_invalid_dishes_are_a_400()
    {
        var restaurant = await _api.NewRestaurantAsync();
        var url = $"/api/restaurants/{restaurant.Id}/dishes";

        foreach (var body in new object[]
        {
            new { price = 10, category = "Starter" },                                           // no name
            new { name = new string('n', 101), price = 10, category = "Starter" },              // name too long
            new { name = "X", description = new string('d', 501), price = 10, category = "Starter" },
            new { name = "X", category = "Starter" },                                           // no price
            new { name = "X", price = 10 },                                                     // no category
            new { name = "X", price = 10, category = "Snack" },                                 // unknown category
            new { name = "X", price = 10, category = 2 },                                       // categories travel as names
        })
        {
            await QuickBiteClient.AssertStatusAsync(await _api.PostAsync(url, body), HttpStatusCode.BadRequest);
        }
    }

    [Fact]
    public async Task All_four_categories_are_accepted()
    {
        var restaurant = await _api.NewRestaurantAsync();
        foreach (var category in new[] { "Starter", "MainCourse", "Dessert", "Beverage" })
            await QuickBiteClient.AssertStatusAsync(
                await _api.PostAsync($"/api/restaurants/{restaurant.Id}/dishes", new { name = category, price = 10, category }), HttpStatusCode.Created);
    }

    [Fact]
    public async Task Adding_a_dish_to_an_unknown_restaurant_is_a_404()
        => Assert.Equal("not_found", await QuickBiteClient.CodeAsync(
            await _api.PostAsync("/api/restaurants/999999/dishes", new { name = "X", price = 10, category = "Starter" }), HttpStatusCode.NotFound));

    // ---------------- US-06
    [Fact]
    public async Task Editing_a_dish_applies_the_same_rules_as_adding()
    {
        var restaurant = await _api.NewRestaurantAsync();
        var dish = await _api.NewDishAsync(restaurant.Id, "Old", 100m, DishCategory.Starter);
        var url = $"/api/restaurants/{restaurant.Id}/dishes/{dish.Id}";

        var edited = await QuickBiteClient.Ok<DishResponse>(await _api.PutAsync(url, new { name = "New", description = "d", price = 150.25m, category = "Dessert" }));
        Assert.Equal(("New", "d", 150.25m, DishCategory.Dessert), (edited.Name, edited.Description, edited.Price, edited.Category));

        await QuickBiteClient.AssertStatusAsync(await _api.PutAsync(url, new { name = "New", price = 0, category = "Dessert" }), HttpStatusCode.BadRequest);
        await QuickBiteClient.AssertStatusAsync(await _api.PutAsync(url, new { name = "", price = 5, category = "Dessert" }), HttpStatusCode.BadRequest);
        await QuickBiteClient.AssertStatusAsync(await _api.PutAsync(url, new { name = "x", price = 10001, category = "Dessert" }), HttpStatusCode.BadRequest);
        // a rejected edit leaves the dish as it was
        Assert.Equal("New", (await _api.GetAsync<DishResponse>(url)).Name);
    }

    [Fact]
    public async Task Editing_an_unknown_dish_or_a_dish_of_another_restaurant_is_a_404()
    {
        var restaurant = await _api.NewRestaurantAsync();
        var other = await _api.NewRestaurantAsync();
        var dish = await _api.NewDishAsync(restaurant.Id);
        var body = new { name = "X", price = 10, category = "Starter" };

        await QuickBiteClient.AssertStatusAsync(await _api.PutAsync($"/api/restaurants/{restaurant.Id}/dishes/999999", body), HttpStatusCode.NotFound);
        await QuickBiteClient.AssertStatusAsync(await _api.PutAsync($"/api/restaurants/{other.Id}/dishes/{dish.Id}", body), HttpStatusCode.NotFound);
        await QuickBiteClient.AssertStatusAsync(await _api.PutAsync($"/api/restaurants/999999/dishes/{dish.Id}", body), HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Changing_a_dishs_name_and_price_does_not_change_an_order_already_placed()
    {
        var s = await _api.NewScenarioAsync();
        var order = await _api.PlaceAsync(s.Customer.Id, s.Restaurant.Id, (s.Tikka.Id, 2)); // 2 x 280 = 560, free delivery

        await QuickBiteClient.Ok<DishResponse>(await _api.PutAsync(
            $"/api/restaurants/{s.Restaurant.Id}/dishes/{s.Tikka.Id}", new { name = "Paneer Tikka DELUXE", price = 999.99m, category = "Starter" }));

        var after = await _api.GetAsync<OrderResponse>($"/api/orders/{order.Id}");
        var line = Assert.Single(after.Items);
        Assert.Equal("Paneer Tikka", line.DishName);
        Assert.Equal(280m, line.UnitPrice);
        Assert.Equal(560m, line.LineTotal);
        Assert.Equal((560m, 0m, 560m), (after.Subtotal, after.DeliveryFee, after.Total));
    }

    // ---------------- US-07
    [Fact]
    public async Task A_dish_can_be_switched_off_and_on_again_and_stays_in_the_menu()
    {
        var restaurant = await _api.NewRestaurantAsync();
        var dish = await _api.NewDishAsync(restaurant.Id);
        var url = $"/api/restaurants/{restaurant.Id}/dishes/{dish.Id}/availability";

        var off = await QuickBiteClient.Ok<DishResponse>(await _api.PatchAsync(url, new { isAvailable = false }));
        var menuWhileOff = await _api.GetAsync<PagedResult<DishResponse>>($"/api/restaurants/{restaurant.Id}/dishes");
        var on = await QuickBiteClient.Ok<DishResponse>(await _api.PatchAsync(url, new { isAvailable = true }));

        Assert.False(off.IsAvailable);
        Assert.False(Assert.Single(menuWhileOff.Items).IsAvailable);    // never deleted
        Assert.True(on.IsAvailable);
    }

    [Fact]
    public async Task Availability_needs_a_value_and_an_existing_dish()
    {
        var restaurant = await _api.NewRestaurantAsync();
        var dish = await _api.NewDishAsync(restaurant.Id);

        await QuickBiteClient.AssertStatusAsync(await _api.PatchAsync($"/api/restaurants/{restaurant.Id}/dishes/{dish.Id}/availability", new { }), HttpStatusCode.BadRequest);
        await QuickBiteClient.AssertStatusAsync(await _api.PatchAsync($"/api/restaurants/{restaurant.Id}/dishes/999999/availability", new { isAvailable = true }), HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Dishes_cannot_be_deleted()
    {
        var restaurant = await _api.NewRestaurantAsync();
        var dish = await _api.NewDishAsync(restaurant.Id);

        var response = await _api.Http.DeleteAsync($"/api/restaurants/{restaurant.Id}/dishes/{dish.Id}");

        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
    }

    // ---------------- US-08
    private async Task<(int RestaurantId, string Base)> MenuAsync()
    {
        var restaurant = await _api.NewRestaurantAsync();
        await _api.NewDishAsync(restaurant.Id, "Soup", 90m, DishCategory.Starter);
        await _api.NewDishAsync(restaurant.Id, "Curry", 300m, DishCategory.MainCourse);
        await _api.NewDishAsync(restaurant.Id, "Biryani", 450m, DishCategory.MainCourse);
        await _api.NewDishAsync(restaurant.Id, "Cake", 120m, DishCategory.Dessert, available: false);
        await _api.NewDishAsync(restaurant.Id, "Lassi", 60m, DishCategory.Beverage);
        return (restaurant.Id, $"/api/restaurants/{restaurant.Id}/dishes");
    }

    private async Task<string> Names(string url)
        => string.Join(",", (await _api.GetAsync<PagedResult<DishResponse>>(url)).Items.Select(d => d.Name));

    [Fact]
    public async Task Menu_filters_by_category_max_price_and_availability()
    {
        var (_, menu) = await MenuAsync();

        Assert.Equal("Biryani,Curry", await Names($"{menu}?category=MainCourse"));
        Assert.Equal("Cake,Lassi,Soup", await Names($"{menu}?maxPrice=120"));              // 120 itself is included
        Assert.Equal("Biryani,Curry,Lassi,Soup", await Names($"{menu}?availableOnly=true"));
        Assert.Equal("Lassi,Soup", await Names($"{menu}?maxPrice=120&availableOnly=true"));
        Assert.Equal("Curry", await Names($"{menu}?category=MainCourse&maxPrice=300&availableOnly=true"));
        Assert.Equal("", await Names($"{menu}?category=Dessert&availableOnly=true"));
    }

    [Fact]
    public async Task Menu_sorts_by_price_or_name_in_either_direction()
    {
        var (_, menu) = await MenuAsync();

        Assert.Equal("Lassi,Soup,Cake,Curry,Biryani", await Names($"{menu}?sortBy=price&sortDirection=asc"));
        Assert.Equal("Biryani,Curry,Cake,Soup,Lassi", await Names($"{menu}?sortBy=price&sortDirection=desc"));
        Assert.Equal("Biryani,Cake,Curry,Lassi,Soup", await Names($"{menu}?sortBy=name&sortDirection=asc"));
        Assert.Equal("Soup,Lassi,Curry,Cake,Biryani", await Names($"{menu}?sortBy=name&sortDirection=desc"));
    }

    [Theory]
    [InlineData("sortBy=rating")]
    [InlineData("sortBy=category")]
    [InlineData("category=Snack")]
    [InlineData("maxPrice=cheap")]
    [InlineData("maxPrice=-5")]
    [InlineData("pageSize=500")]
    public async Task Invalid_menu_queries_are_a_400(string query)
    {
        var (_, menu) = await MenuAsync();
        await QuickBiteClient.AssertStatusAsync(await _api.GetAsync($"{menu}?{query}"), HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Menu_is_paged_with_total_counts()
    {
        var (_, menu) = await MenuAsync();

        var page2 = await _api.GetAsync<PagedResult<DishResponse>>($"{menu}?sortBy=name&pageSize=2&page=2");

        Assert.Equal(5, page2.TotalCount);
        Assert.Equal(3, page2.TotalPages);
        Assert.Equal(new[] { "Curry", "Lassi" }, page2.Items.Select(d => d.Name));
    }

    [Fact]
    public async Task A_restaurants_menu_only_contains_its_own_dishes()
    {
        var (_, menu) = await MenuAsync();
        var other = await _api.NewRestaurantAsync();
        await _api.NewDishAsync(other.Id, "Only Here");

        Assert.DoesNotContain("Only Here", await Names(menu));
        Assert.Equal("Only Here", await Names($"/api/restaurants/{other.Id}/dishes"));
    }

    [Fact]
    public async Task Menu_of_an_unknown_restaurant_is_a_404()
        => Assert.Equal("not_found", await QuickBiteClient.CodeAsync(await _api.GetAsync("/api/restaurants/999999/dishes"), HttpStatusCode.NotFound));
}
