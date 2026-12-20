using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using QuickBite.Application.Restaurants;
using QuickBite.Infrastructure.Persistence;
using QuickBite.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;

namespace QuickBite.IntegrationTests;

/// <summary>Cross-cutting rules: the global exception handler and the "order history is permanent" guarantee.</summary>
[Collection(ApiCollection.Name)]
public class ErrorHandlingAndPersistenceTests
{
    private readonly ApiFactory _factory;
    private readonly QuickBiteClient _api;

    public ErrorHandlingAndPersistenceTests(ApiFactory factory)
    {
        _factory = factory;
        _api = new QuickBiteClient(factory.CreateApiClient());
    }

    private sealed class ExplodingRestaurantService : IRestaurantService
    {
        public Task<RestaurantResponse> CreateAsync(CreateRestaurantRequest request, CancellationToken ct) => throw Boom();
        public Task<RestaurantResponse> GetAsync(int id, CancellationToken ct) => throw Boom();
        public Task<QuickBite.Application.Common.PagedResult<RestaurantResponse>> ListAsync(RestaurantListQuery query, CancellationToken ct) => throw Boom();
        public Task<RestaurantResponse> SetOpenStatusAsync(int id, bool isOpen, CancellationToken ct) => throw Boom();
        private static Exception Boom() => new InvalidOperationException("secret-connection-string-password=hunter2");
    }

    [Fact]
    public async Task An_unexpected_exception_becomes_a_500_problem_without_leaking_details()
    {
        using var broken = _factory.WithWebHostBuilder(b =>
            b.ConfigureServices(s => s.AddScoped<IRestaurantService, ExplodingRestaurantService>()));
        var client = new QuickBiteClient(broken.CreateClient());

        var response = await client.GetAsync("/api/restaurants/1");

        var problem = await QuickBiteClient.ProblemAsync(response, HttpStatusCode.InternalServerError);
        Assert.DoesNotContain("hunter2", problem.ToString());
        Assert.DoesNotContain("InvalidOperationException", problem.ToString());
        Assert.True(problem.TryGetProperty("traceId", out _));
    }

    [Fact]
    public async Task Unknown_routes_and_wrong_methods_are_not_server_errors()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await _api.GetAsync("/api/nothing-here")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _api.GetAsync("/api/restaurants/not-a-number")).StatusCode);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await _api.Http.DeleteAsync("/api/restaurants/1")).StatusCode);
    }

    // ---- "Order history is permanent": the database itself refuses to erase it.
    [Fact]
    public async Task A_customer_or_restaurant_with_orders_cannot_be_deleted_so_history_survives()
    {
        var s = await _api.NewScenarioAsync();
        await _api.PlaceAsync(s.Customer.Id, s.Restaurant.Id, (s.Tikka.Id, 1));

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuickBiteDbContext>();

        var deleteCustomer = await Assert.ThrowsAsync<PostgresException>(() =>
            db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM customers WHERE \"Id\" = {s.Customer.Id}"));
        var deleteRestaurant = await Assert.ThrowsAsync<PostgresException>(() =>
            db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM restaurants WHERE \"Id\" = {s.Restaurant.Id}"));
        var deleteDish = await Assert.ThrowsAsync<PostgresException>(() =>
            db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM dishes WHERE \"Id\" = {s.Tikka.Id}"));

        Assert.All(new[] { deleteCustomer, deleteRestaurant, deleteDish }, e => Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, e.SqlState));
        Assert.Equal(1, await db.Orders.CountAsync(o => o.CustomerId == s.Customer.Id));
    }

    [Fact]
    public async Task The_database_refuses_inconsistent_money_even_if_the_application_is_bypassed()
    {
        var s = await _api.NewScenarioAsync();
        var order = await _api.PlaceAsync(s.Customer.Id, s.Restaurant.Id, (s.Tikka.Id, 1));

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuickBiteDbContext>();

        var ex = await Assert.ThrowsAsync<PostgresException>(() =>
            db.Database.ExecuteSqlInterpolatedAsync($"UPDATE orders SET \"Total\" = 1 WHERE \"Id\" = {order.Id}"));
        Assert.Equal(PostgresErrorCodes.CheckViolation, ex.SqlState);
    }

    [Fact]
    public async Task Prices_are_stored_with_exactly_two_decimals()
    {
        var s = await _api.NewScenarioAsync();
        var order = await _api.PlaceAsync(s.Customer.Id, s.Restaurant.Id, (s.Chai.Id, 3));

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuickBiteDbContext>();
        var scale = await db.Database.SqlQuery<int>(
            $"SELECT scale(\"Total\") AS \"Value\" FROM orders WHERE \"Id\" = {order.Id}").SingleAsync();

        Assert.Equal(2, scale);
    }
}
