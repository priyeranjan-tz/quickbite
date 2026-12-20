using System.Net;
using QuickBite.Application.Common;
using QuickBite.Application.Restaurants;
using QuickBite.IntegrationTests.Infrastructure;

namespace QuickBite.IntegrationTests;

/// <summary>US-01 to US-04.</summary>
[Collection(ApiCollection.Name)]
public class RestaurantEndpointsTests
{
    private readonly QuickBiteClient _api;

    public RestaurantEndpointsTests(ApiFactory factory) => _api = new QuickBiteClient(factory.CreateApiClient());

    // ---------------- US-01
    [Fact]
    public async Task Onboarding_returns_201_with_identifier_location_closed_state_and_join_time()
    {
        var before = DateTimeOffset.UtcNow.AddMinutes(-1);

        var response = await _api.PostAsync("/api/restaurants", new { name = "Spice Route", city = "Pune" });

        var created = await QuickBiteClient.Ok<RestaurantResponse>(response, HttpStatusCode.Created);
        Assert.True(created.Id > 0);
        Assert.False(created.IsOpen);                      // AC2: starts closed
        Assert.True(created.JoinedAt > before);            // AC2: join time recorded
        Assert.Equal(0, created.AvailableDishCount);
        Assert.EndsWith($"/api/restaurants/{created.Id}", response.Headers.Location!.AbsolutePath); // AC3
        // ...and the Location actually works
        Assert.Equal("Spice Route", (await _api.GetAsync<RestaurantResponse>(response.Headers.Location!.PathAndQuery)).Name);
    }

    [Fact]
    public async Task Name_of_exactly_100_characters_is_accepted()
        => await QuickBiteClient.AssertStatusAsync(
            await _api.PostAsync("/api/restaurants", new { name = new string('a', 100), city = "Pune" }), HttpStatusCode.Created);

    [Theory]
    [InlineData(101, "Pune")]      // name too long
    [InlineData(0, "Pune")]        // name missing
    [InlineData(5, "")]            // city empty
    [InlineData(5, "   ")]         // city blank
    public async Task Invalid_restaurants_are_a_400(int nameLength, string city)
        => await QuickBiteClient.AssertStatusAsync(
            await _api.PostAsync("/api/restaurants", new { name = new string('a', nameLength), city }), HttpStatusCode.BadRequest);

    [Fact]
    public async Task Missing_fields_and_empty_bodies_are_a_400()
    {
        await QuickBiteClient.AssertStatusAsync(await _api.PostAsync("/api/restaurants", new { name = "No city" }), HttpStatusCode.BadRequest);
        await QuickBiteClient.AssertStatusAsync(await _api.PostAsync("/api/restaurants", new { }), HttpStatusCode.BadRequest);
        await QuickBiteClient.AssertStatusAsync(
            await _api.Http.PostAsync("/api/restaurants", new StringContent("{ not json", System.Text.Encoding.UTF8, "application/json")),
            HttpStatusCode.BadRequest);
    }

    // ---------------- US-03
    [Fact]
    public async Task Viewing_shows_name_city_open_state_and_available_dish_count()
    {
        var restaurant = await _api.NewRestaurantAsync(open: true, city: "Chennai", name: "Dosa Corner");
        await _api.NewDishAsync(restaurant.Id);
        await _api.NewDishAsync(restaurant.Id);
        await _api.NewDishAsync(restaurant.Id, available: false);

        var view = await _api.GetAsync<RestaurantResponse>($"/api/restaurants/{restaurant.Id}");

        Assert.Equal("Dosa Corner", view.Name);
        Assert.Equal("Chennai", view.City);
        Assert.True(view.IsOpen);
        Assert.Equal(2, view.AvailableDishCount);
    }

    [Fact]
    public async Task Viewing_an_unknown_restaurant_is_a_404()
        => Assert.Equal("not_found", await QuickBiteClient.CodeAsync(await _api.GetAsync("/api/restaurants/999999"), HttpStatusCode.NotFound));

    // ---------------- US-04
    [Fact]
    public async Task A_restaurant_can_be_opened_and_closed_and_still_appears_in_browsing_while_closed()
    {
        var city = QuickBiteClient.Unique("City");
        var restaurant = await _api.NewRestaurantAsync(open: false, city: city);

        var opened = await QuickBiteClient.Ok<RestaurantResponse>(await _api.PatchAsync($"/api/restaurants/{restaurant.Id}/open-status", new { isOpen = true }));
        var closed = await QuickBiteClient.Ok<RestaurantResponse>(await _api.PatchAsync($"/api/restaurants/{restaurant.Id}/open-status", new { isOpen = false }));
        var listed = await _api.GetAsync<PagedResult<RestaurantResponse>>($"/api/restaurants?city={city}");

        Assert.True(opened.IsOpen);
        Assert.False(closed.IsOpen);
        Assert.Equal(restaurant.Id, Assert.Single(listed.Items).Id);   // AC2: closed restaurants are still listed
        Assert.False(listed.Items[0].IsOpen);
    }

    [Fact]
    public async Task Open_status_needs_a_value_and_a_real_restaurant()
    {
        var restaurant = await _api.NewRestaurantAsync();
        await QuickBiteClient.AssertStatusAsync(await _api.PatchAsync($"/api/restaurants/{restaurant.Id}/open-status", new { }), HttpStatusCode.BadRequest);
        await QuickBiteClient.AssertStatusAsync(await _api.PatchAsync("/api/restaurants/999999/open-status", new { isOpen = true }), HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Closing_a_restaurant_does_not_change_orders_already_placed()
    {
        var s = await _api.NewScenarioAsync();
        var order = await _api.PlaceAsync(s.Customer.Id, s.Restaurant.Id, (s.Tikka.Id, 1));

        await _api.PatchAsync($"/api/restaurants/{s.Restaurant.Id}/open-status", new { isOpen = false });

        var after = await _api.GetAsync<QuickBite.Application.Orders.OrderResponse>($"/api/orders/{order.Id}");
        Assert.Equal(order.Status, after.Status);
        Assert.Equal(order.Total, after.Total);
    }

    // ---------------- US-02
    [Fact]
    public async Task Browsing_filters_by_city_and_open_state()
    {
        var city = QuickBiteClient.Unique("City");
        var open = await _api.NewRestaurantAsync(open: true, city: city);
        await _api.NewRestaurantAsync(open: false, city: city);
        await _api.NewRestaurantAsync(open: true);                       // other city

        var inCity = await _api.GetAsync<PagedResult<RestaurantResponse>>($"/api/restaurants?city={city}");
        var openInCity = await _api.GetAsync<PagedResult<RestaurantResponse>>($"/api/restaurants?city={city.ToUpperInvariant()}&isOpen=true");
        var closedInCity = await _api.GetAsync<PagedResult<RestaurantResponse>>($"/api/restaurants?city={city}&isOpen=false");

        Assert.Equal(2, inCity.TotalCount);
        Assert.Equal(open.Id, Assert.Single(openInCity.Items).Id);       // city match ignores case
        Assert.False(Assert.Single(closedInCity.Items).IsOpen);
    }

    [Fact]
    public async Task Browsing_sorts_by_name_or_join_date_ascending_or_descending()
    {
        var city = QuickBiteClient.Unique("City");
        await _api.NewRestaurantAsync(city: city, name: "Bravo");        // joined first
        await _api.NewRestaurantAsync(city: city, name: "Alpha");
        await _api.NewRestaurantAsync(city: city, name: "Charlie");      // joined last

        async Task<string> Names(string query)
            => string.Join(",", (await _api.GetAsync<PagedResult<RestaurantResponse>>($"/api/restaurants?city={city}&{query}")).Items.Select(r => r.Name));

        Assert.Equal("Alpha,Bravo,Charlie", await Names("sortBy=name&sortDirection=asc"));
        Assert.Equal("Charlie,Bravo,Alpha", await Names("sortBy=Name&sortDirection=Desc"));
        Assert.Equal("Bravo,Alpha,Charlie", await Names("sortBy=joinedAt&sortDirection=asc"));
        Assert.Equal("Charlie,Alpha,Bravo", await Names("sortBy=joinedAt&sortDirection=desc"));
        Assert.Equal("Alpha,Bravo,Charlie", await Names(""));            // default: name ascending
    }

    [Theory]
    [InlineData("sortBy=rating")]
    [InlineData("sortBy=")]
    [InlineData("sortBy=7")]
    [InlineData("sortDirection=sideways")]
    [InlineData("page=0")]
    [InlineData("page=-1")]
    [InlineData("pageSize=0")]
    [InlineData("pageSize=101")]
    [InlineData("page=abc")]
    [InlineData("isOpen=maybe")]
    public async Task Unsupported_sorting_and_paging_values_are_a_400(string query)
        => await QuickBiteClient.AssertStatusAsync(await _api.GetAsync($"/api/restaurants?{query}"), HttpStatusCode.BadRequest);

    [Fact]
    public async Task Results_are_paged_with_total_counts_and_pages()
    {
        var city = QuickBiteClient.Unique("City");
        for (var i = 0; i < 5; i++)
            await _api.NewRestaurantAsync(city: city, name: $"R{i}");

        var page1 = await _api.GetAsync<PagedResult<RestaurantResponse>>($"/api/restaurants?city={city}&pageSize=2&page=1");
        var page3 = await _api.GetAsync<PagedResult<RestaurantResponse>>($"/api/restaurants?city={city}&pageSize=2&page=3");
        var page4 = await _api.GetAsync<PagedResult<RestaurantResponse>>($"/api/restaurants?city={city}&pageSize=2&page=4");

        Assert.Equal(5, page1.TotalCount);
        Assert.Equal(3, page1.TotalPages);
        Assert.Equal(new[] { "R0", "R1" }, page1.Items.Select(r => r.Name));
        Assert.Equal(new[] { "R4" }, page3.Items.Select(r => r.Name));
        Assert.Empty(page4.Items);
        Assert.Equal(5, page4.TotalCount);
    }

    [Fact]
    public async Task Default_page_is_the_first_page_of_a_sensible_size()
    {
        var result = await _api.GetAsync<PagedResult<RestaurantResponse>>("/api/restaurants");

        Assert.Equal(1, result.Page);
        Assert.InRange(result.PageSize, 1, PagedQuery.MaxPageSize);
    }
}
