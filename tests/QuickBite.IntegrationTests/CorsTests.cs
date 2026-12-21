using System.Net;
using System.Net.Http.Json;
using QuickBite.IntegrationTests.Infrastructure;

namespace QuickBite.IntegrationTests;

/// <summary>
/// Storefront spec FR-24: the browser app (a different origin) may call the API, and may read the API's error
/// responses too - a 404/409/422 without CORS headers is invisible to the browser, which would see only "network error".
/// </summary>
[Collection(ApiCollection.Name)]
public class CorsTests(ApiFactory factory)
{
    private const string AllowedOrigin = "http://localhost:4200";
    private const string OtherOrigin = "http://evil.example";

    private static HttpRequestMessage Request(HttpMethod method, string url, string origin, HttpContent? content = null)
    {
        var request = new HttpRequestMessage(method, url) { Content = content };
        request.Headers.Add("Origin", origin);
        return request;
    }

    private static string? AllowOrigin(HttpResponseMessage response)
        => response.Headers.TryGetValues("Access-Control-Allow-Origin", out var values) ? values.Single() : null;

    [Fact]
    public async Task An_allowed_origin_can_read_a_successful_response()
    {
        var client = factory.CreateApiClient();

        var response = await client.SendAsync(Request(HttpMethod.Get, "/api/restaurants", AllowedOrigin));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(AllowedOrigin, AllowOrigin(response));
    }

    [Fact]
    public async Task An_allowed_origin_can_read_a_404_error_response()
    {
        var client = factory.CreateApiClient();

        var response = await client.SendAsync(Request(HttpMethod.Get, "/api/orders/999999", AllowedOrigin));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(AllowedOrigin, AllowOrigin(response));
        // The body is still the problem document the front end renders.
        Assert.Contains("Not found", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task An_allowed_origin_can_read_a_422_error_response()
    {
        var client = factory.CreateApiClient();
        var restaurant = await (await client.PostAsJsonAsync("/api/restaurants", new { name = "Cors Cafe", city = "Pune" }))
            .Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        var restaurantId = restaurant.GetProperty("id").GetInt32();
        await client.PatchAsJsonAsync($"/api/restaurants/{restaurantId}/open-status", new { isOpen = false });
        var customer = await (await client.PostAsJsonAsync("/api/customers",
                new { fullName = "Cors Customer", email = $"cors-{Guid.NewGuid():N}@example.com", phone = "9876543210" }))
            .Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();

        var response = await client.SendAsync(Request(HttpMethod.Post, "/api/orders", AllowedOrigin,
            JsonContent.Create(new
            {
                customerId = customer.GetProperty("id").GetInt32(),
                restaurantId,
                items = new[] { new { dishId = 1, quantity = 1 } }
            })));

        Assert.Equal((HttpStatusCode)422, response.StatusCode);
        Assert.Equal(AllowedOrigin, AllowOrigin(response));
    }

    [Fact]
    public async Task A_preflight_from_an_allowed_origin_is_answered_for_PATCH_with_a_json_body()
    {
        var client = factory.CreateApiClient();
        var preflight = Request(HttpMethod.Options, "/api/orders/1/status", AllowedOrigin);
        preflight.Headers.Add("Access-Control-Request-Method", "PATCH");
        preflight.Headers.Add("Access-Control-Request-Headers", "content-type");

        var response = await client.SendAsync(preflight);

        Assert.True(response.IsSuccessStatusCode, $"Preflight answered {(int)response.StatusCode}.");
        Assert.Equal(AllowedOrigin, AllowOrigin(response));
        Assert.Contains("PATCH", string.Join(",", response.Headers.GetValues("Access-Control-Allow-Methods")));
    }

    [Fact]
    public async Task Another_origin_gets_no_cors_header()
    {
        var client = factory.CreateApiClient();

        var ok = await client.SendAsync(Request(HttpMethod.Get, "/api/restaurants", OtherOrigin));
        var notFound = await client.SendAsync(Request(HttpMethod.Get, "/api/orders/999999", OtherOrigin));

        Assert.Null(AllowOrigin(ok));
        Assert.Null(AllowOrigin(notFound));
    }
}
