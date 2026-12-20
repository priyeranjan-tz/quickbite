using System.Net;
using QuickBite.Application.Common;
using QuickBite.Application.Menu;
using QuickBite.Domain.Menu;
using QuickBite.Domain.Orders;
using QuickBite.IntegrationTests.Infrastructure;

namespace QuickBite.IntegrationTests;

/// <summary>US-15.</summary>
[Collection(ApiCollection.Name)]
public class VegetarianDishesTests
{
    private readonly QuickBiteClient _api;

    public VegetarianDishesTests(ApiFactory factory) => _api = new QuickBiteClient(factory.CreateApiClient());

    [Fact]
    public async Task A_manager_can_mark_a_dish_vegetarian_when_adding_it()
    {
        var restaurant = await _api.NewRestaurantAsync();

        var veg = await QuickBiteClient.Ok<DishResponse>(await _api.PostAsync($"/api/restaurants/{restaurant.Id}/dishes",
            new { name = "Dal", price = 120, category = "MainCourse", isVegetarian = true }), HttpStatusCode.Created);
        var plain = await QuickBiteClient.Ok<DishResponse>(await _api.PostAsync($"/api/restaurants/{restaurant.Id}/dishes",
            new { name = "Chicken", price = 220, category = "MainCourse" }), HttpStatusCode.Created);

        Assert.True(veg.IsVegetarian);
        Assert.False(plain.IsVegetarian);                                  // omitted means not vegetarian
    }

    [Fact]
    public async Task A_manager_can_mark_a_dish_vegetarian_or_not_when_editing_it()
    {
        var restaurant = await _api.NewRestaurantAsync();
        var dish = await _api.NewDishAsync(restaurant.Id, "Soup", 80m, DishCategory.Starter);
        var url = $"/api/restaurants/{restaurant.Id}/dishes/{dish.Id}";

        var marked = await QuickBiteClient.Ok<DishResponse>(await _api.PutAsync(url, new { name = "Soup", price = 80, category = "Starter", isVegetarian = true }));
        var unmarked = await QuickBiteClient.Ok<DishResponse>(await _api.PutAsync(url, new { name = "Soup", price = 80, category = "Starter", isVegetarian = false }));

        Assert.True(marked.IsVegetarian);
        Assert.False(unmarked.IsVegetarian);
    }

    [Fact]
    public async Task Editing_without_the_flag_leaves_it_as_it_was()
    {
        var restaurant = await _api.NewRestaurantAsync();
        var created = await QuickBiteClient.Ok<DishResponse>(await _api.PostAsync($"/api/restaurants/{restaurant.Id}/dishes",
            new { name = "Palak Paneer", price = 200, category = "MainCourse", isVegetarian = true }), HttpStatusCode.Created);

        // An older client that has never heard of isVegetarian edits the price.
        var edited = await QuickBiteClient.Ok<DishResponse>(await _api.PutAsync($"/api/restaurants/{restaurant.Id}/dishes/{created.Id}",
            new { name = "Palak Paneer", price = 210, category = "MainCourse" }));

        Assert.Equal(210m, edited.Price);
        Assert.True(edited.IsVegetarian);
    }

    [Fact]
    public async Task The_menu_shows_the_flag_and_can_be_filtered_to_vegetarian_dishes_only()
    {
        var restaurant = await _api.NewRestaurantAsync();
        await _api.PostAsync($"/api/restaurants/{restaurant.Id}/dishes", new { name = "Aloo Gobi", price = 150, category = "MainCourse", isVegetarian = true });
        await _api.PostAsync($"/api/restaurants/{restaurant.Id}/dishes", new { name = "Kebab", price = 300, category = "Starter" });
        await _api.PostAsync($"/api/restaurants/{restaurant.Id}/dishes", new { name = "Raita", price = 60, category = "Starter", isVegetarian = true });
        var url = $"/api/restaurants/{restaurant.Id}/dishes";

        var all = await _api.GetAsync<PagedResult<DishResponse>>($"{url}?sortBy=name");
        var vegOnly = await _api.GetAsync<PagedResult<DishResponse>>($"{url}?vegetarianOnly=true&sortBy=name");
        var vegStarters = await _api.GetAsync<PagedResult<DishResponse>>($"{url}?vegetarianOnly=true&category=Starter");
        var notFiltered = await _api.GetAsync<PagedResult<DishResponse>>($"{url}?vegetarianOnly=false");

        Assert.Equal(new[] { ("Aloo Gobi", true), ("Kebab", false), ("Raita", true) }, all.Items.Select(d => (d.Name, d.IsVegetarian)));
        Assert.Equal(new[] { "Aloo Gobi", "Raita" }, vegOnly.Items.Select(d => d.Name));
        Assert.Equal(2, vegOnly.TotalCount);
        Assert.Equal("Raita", Assert.Single(vegStarters.Items).Name);
        Assert.Equal(3, notFiltered.TotalCount);
    }

    [Fact]
    public async Task Vegetarian_filter_combines_with_availability_and_price()
    {
        var restaurant = await _api.NewRestaurantAsync();
        await _api.PostAsync($"/api/restaurants/{restaurant.Id}/dishes", new { name = "Cheap Veg", price = 50, category = "Starter", isVegetarian = true });
        await _api.PostAsync($"/api/restaurants/{restaurant.Id}/dishes", new { name = "Pricey Veg", price = 500, category = "Starter", isVegetarian = true });
        var soldOut = await QuickBiteClient.Ok<DishResponse>(await _api.PostAsync($"/api/restaurants/{restaurant.Id}/dishes",
            new { name = "Sold Out Veg", price = 40, category = "Starter", isVegetarian = true }), HttpStatusCode.Created);
        await _api.PatchAsync($"/api/restaurants/{restaurant.Id}/dishes/{soldOut.Id}/availability", new { isAvailable = false });

        var result = await _api.GetAsync<PagedResult<DishResponse>>(
            $"/api/restaurants/{restaurant.Id}/dishes?vegetarianOnly=true&availableOnly=true&maxPrice=100");

        Assert.Equal("Cheap Veg", Assert.Single(result.Items).Name);
    }

    [Fact]
    public async Task A_non_boolean_flag_is_a_400()
    {
        var restaurant = await _api.NewRestaurantAsync();

        await QuickBiteClient.AssertStatusAsync(await _api.PostAsync($"/api/restaurants/{restaurant.Id}/dishes",
            new { name = "X", price = 10, category = "Starter", isVegetarian = "maybe" }), HttpStatusCode.BadRequest);
        await QuickBiteClient.AssertStatusAsync(await _api.GetAsync($"/api/restaurants/{restaurant.Id}/dishes?vegetarianOnly=maybe"), HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Vegetarian_flag_has_no_effect_on_ordering_or_the_price_snapshot()
    {
        var s = await _api.NewScenarioAsync();
        var veg = await QuickBiteClient.Ok<DishResponse>(await _api.PostAsync($"/api/restaurants/{s.Restaurant.Id}/dishes",
            new { name = "Veg Biryani", price = 300, category = "MainCourse", isVegetarian = true }), HttpStatusCode.Created);

        var order = await _api.PlaceAsync(s.Customer.Id, s.Restaurant.Id, (veg.Id, 1));

        Assert.Equal(340m, order.Total);   // 300 + 40 delivery
    }
}
