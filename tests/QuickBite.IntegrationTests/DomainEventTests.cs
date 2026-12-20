using System.Net;
using Microsoft.Extensions.Logging;
using QuickBite.Application.Orders;
using QuickBite.Domain.Orders;
using QuickBite.IntegrationTests.Infrastructure;

namespace QuickBite.IntegrationTests;

/// <summary>
/// Domain events travel through the real pipeline: the aggregate records them, <c>SaveChangesAsync</c> commits to
/// PostgreSQL, and only then are the handlers (here: the structured logging the assignment asks for) run.
/// </summary>
[Collection(ApiCollection.Name)]
public class DomainEventTests
{
    private readonly ApiFactory _factory;
    private readonly QuickBiteClient _api;

    public DomainEventTests(ApiFactory factory)
    {
        _factory = factory;
        _api = new QuickBiteClient(factory.CreateApiClient());
    }

    private IEnumerable<CapturedLog> LogsFor(int orderId, string fragment)
        => _factory.Logs.Entries.Where(l => l.Get<int?>("OrderId") == orderId && l.Message.Contains(fragment, StringComparison.Ordinal));

    [Fact]
    public async Task Placing_an_order_logs_it_once_with_the_id_the_database_assigned()
    {
        var s = await _api.NewScenarioAsync();

        var order = await _api.PlaceAsync(s.Customer.Id, s.Restaurant.Id, (s.Tikka.Id, 1), (s.Chai.Id, 2));

        var log = Assert.Single(LogsFor(order.Id, "placed"));     // the id exists, so the event ran after the commit
        Assert.Equal(LogLevel.Information, log.Level);
        Assert.Equal(s.Customer.Id, log.Get<int>("CustomerId"));
        Assert.Equal(s.Restaurant.Id, log.Get<int>("RestaurantId"));
        Assert.Equal(2, log.Get<int>("DishCount"));
        Assert.Equal(order.Total, log.Get<decimal>("Total"));
    }

    [Fact]
    public async Task A_rejected_order_publishes_nothing()
    {
        var s = await _api.NewScenarioAsync();
        await _api.PatchAsync($"/api/restaurants/{s.Restaurant.Id}/open-status", new { isOpen = false });
        var before = _factory.Logs.Entries.Count(l => l.Message.Contains(" placed by customer ", StringComparison.Ordinal));

        var response = await _api.PlaceRawAsync(s.Customer.Id, s.Restaurant.Id, (s.Tikka.Id, 1));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal(before, _factory.Logs.Entries.Count(l => l.Message.Contains(" placed by customer ", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task A_status_change_logs_the_previous_and_the_new_status()
    {
        var s = await _api.NewScenarioAsync();
        var order = await _api.PlaceAsync(s.Customer.Id, s.Restaurant.Id, (s.Tikka.Id, 1));

        await QuickBiteClient.Ok<OrderResponse>(await _api.AdvanceAsync(order.Id, OrderStatus.Preparing));

        var log = Assert.Single(LogsFor(order.Id, "status changed"));
        Assert.Equal(OrderStatus.Placed, log.Get<OrderStatus>("PreviousStatus"));
        Assert.Equal(OrderStatus.Preparing, log.Get<OrderStatus>("NewStatus"));
    }

    [Fact]
    public async Task Cancelling_logs_the_status_change_to_Cancelled()
    {
        var s = await _api.NewScenarioAsync();
        var order = await _api.PlaceAsync(s.Customer.Id, s.Restaurant.Id, (s.Tikka.Id, 1));

        await QuickBiteClient.Ok<OrderResponse>(await _api.CancelAsync(order.Id));

        var log = Assert.Single(LogsFor(order.Id, "status changed"));
        Assert.Equal(OrderStatus.Cancelled, log.Get<OrderStatus>("NewStatus"));
        Assert.Single(LogsFor(order.Id, "cancelled by customer"));
    }

    // The property that makes "publish after commit" matter: a change the database refused must not be announced.
    [Fact]
    public async Task When_two_requests_race_only_the_one_that_committed_is_announced()
    {
        for (var round = 0; round < 8; round++)
        {
            var s = await _api.NewScenarioAsync();
            var order = await _api.PlaceAsync(s.Customer.Id, s.Restaurant.Id, (s.Tikka.Id, 1));

            var responses = await Task.WhenAll(_api.CancelAsync(order.Id), _api.AdvanceAsync(order.Id, OrderStatus.Preparing));

            var winner = responses[0].StatusCode == HttpStatusCode.OK ? OrderStatus.Cancelled : OrderStatus.Preparing;
            var announced = Assert.Single(LogsFor(order.Id, "status changed"));      // not two: the loser rolled back
            Assert.Equal(winner, announced.Get<OrderStatus>("NewStatus"));
        }
    }
}
