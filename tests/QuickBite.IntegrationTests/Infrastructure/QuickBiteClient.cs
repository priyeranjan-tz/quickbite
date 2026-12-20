using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using QuickBite.Application.Common;
using QuickBite.Application.Customers;
using QuickBite.Application.Menu;
using QuickBite.Application.Orders;
using QuickBite.Application.Restaurants;
using QuickBite.Domain.Menu;
using QuickBite.Domain.Orders;

namespace QuickBite.IntegrationTests.Infrastructure;

/// <summary>Thin typed wrapper over HttpClient plus builders that create test data through the public API.</summary>
public sealed class QuickBiteClient(HttpClient http)
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public HttpClient Http { get; } = http;

    // ---- raw verbs
    public Task<HttpResponseMessage> PostAsync(string url, object? body = null) => Http.PostAsJsonAsync(url, body ?? new { }, Json);
    public Task<HttpResponseMessage> PutAsync(string url, object body) => Http.PutAsJsonAsync(url, body, Json);
    public Task<HttpResponseMessage> PatchAsync(string url, object body)
        => Http.SendAsync(new HttpRequestMessage(HttpMethod.Patch, url) { Content = JsonContent.Create(body, options: Json) });
    public Task<HttpResponseMessage> GetAsync(string url) => Http.GetAsync(url);

    public static async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        return JsonSerializer.Deserialize<T>(text, Json) ?? throw new InvalidOperationException($"Empty body: {text}");
    }

    public static async Task<T> Ok<T>(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        Assert.True(response.StatusCode == expected, $"Expected {(int)expected} but got {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return await ReadAsync<T>(response);
    }

    public async Task<T> GetAsync<T>(string url) => await Ok<T>(await GetAsync(url));

    // ---- builders
    public static string Unique(string prefix = "x") => $"{prefix}-{Guid.NewGuid():N}";

    public async Task<RestaurantResponse> NewRestaurantAsync(bool open = true, string? city = null, string? name = null)
    {
        var created = await Ok<RestaurantResponse>(
            await PostAsync("/api/restaurants", new { name = name ?? Unique("Rest"), city = city ?? Unique("City") }), HttpStatusCode.Created);
        return open ? await Ok<RestaurantResponse>(await PatchAsync($"/api/restaurants/{created.Id}/open-status", new { isOpen = true })) : created;
    }

    public async Task<DishResponse> NewDishAsync(int restaurantId, string? name = null, decimal price = 100m,
        DishCategory category = DishCategory.MainCourse, bool available = true, string? description = null)
    {
        var dish = await Ok<DishResponse>(
            await PostAsync($"/api/restaurants/{restaurantId}/dishes", new { name = name ?? Unique("Dish"), description, price, category }),
            HttpStatusCode.Created);

        return available
            ? dish
            : await Ok<DishResponse>(await PatchAsync($"/api/restaurants/{restaurantId}/dishes/{dish.Id}/availability", new { isAvailable = false }));
    }

    public async Task<CustomerResponse> NewCustomerAsync(string? email = null)
        => await Ok<CustomerResponse>(
            await PostAsync("/api/customers", new { fullName = "Asha Verma", email = email ?? $"{Unique("c")}@example.com", phone = "9876543210" }),
            HttpStatusCode.Created);

    public Task<HttpResponseMessage> PlaceRawAsync(int customerId, int restaurantId, params (int dishId, int quantity)[] items)
        => PostAsync("/api/orders", new
        {
            customerId,
            restaurantId,
            items = items.Select(i => new { dishId = i.dishId, quantity = i.quantity }).ToArray()
        });

    public async Task<OrderResponse> PlaceAsync(int customerId, int restaurantId, params (int dishId, int quantity)[] items)
        => await Ok<OrderResponse>(await PlaceRawAsync(customerId, restaurantId, items), HttpStatusCode.Created);

    /// <summary>A ready-to-order scenario: an open restaurant with a few dishes and a customer.</summary>
    public async Task<Scenario> NewScenarioAsync()
    {
        var restaurant = await NewRestaurantAsync();
        var customer = await NewCustomerAsync();
        var tikka = await NewDishAsync(restaurant.Id, "Paneer Tikka", 280m, DishCategory.Starter);
        var chai = await NewDishAsync(restaurant.Id, "Masala Chai", 20m, DishCategory.Beverage);
        return new Scenario(restaurant, customer, tikka, chai);
    }

    public Task<HttpResponseMessage> AdvanceAsync(int orderId, OrderStatus status) => PatchAsync($"/api/orders/{orderId}/status", new { status });
    public Task<HttpResponseMessage> CancelAsync(int orderId, string reason = "Changed my mind") => PostAsync($"/api/orders/{orderId}/cancel", new { reason });

    // ---- problem+json helpers
    public static async Task<JsonElement> ProblemAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expected, $"Expected {(int)expected} but got {(int)response.StatusCode}: {text}");
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        return JsonDocument.Parse(text).RootElement.Clone();
    }

    public static async Task<string?> CodeAsync(HttpResponseMessage response, HttpStatusCode expected)
        => (await ProblemAsync(response, expected)).GetProperty("code").GetString();

    public static async Task AssertStatusAsync(HttpResponseMessage response, HttpStatusCode expected)
        => Assert.True(response.StatusCode == expected, $"Expected {(int)expected} but got {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
}

public sealed record Scenario(RestaurantResponse Restaurant, CustomerResponse Customer, DishResponse Tikka, DishResponse Chai);
