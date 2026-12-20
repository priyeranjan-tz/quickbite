using System.Net;
using QuickBite.Application.Common;
using QuickBite.Application.Orders;
using QuickBite.Domain.Menu;
using QuickBite.Domain.Orders;
using QuickBite.IntegrationTests.Infrastructure;

namespace QuickBite.IntegrationTests;

/// <summary>US-12, US-13, US-14 (Sprint 1 behaviour; Sprint 2 adds the cancellation reason on top).</summary>
[Collection(ApiCollection.Name)]
public class OrderLifecycleTests
{
    private readonly QuickBiteClient _api;

    public OrderLifecycleTests(ApiFactory factory) => _api = new QuickBiteClient(factory.CreateApiClient());

    private async Task<(Scenario S, OrderResponse Order)> NewOrderAsync()
    {
        var s = await _api.NewScenarioAsync();
        return (s, await _api.PlaceAsync(s.Customer.Id, s.Restaurant.Id, (s.Tikka.Id, 1)));
    }

    // ---------------- US-13
    [Fact]
    public async Task Manager_moves_an_order_forward_one_step_at_a_time_and_the_change_time_is_recorded()
    {
        var (_, order) = await NewOrderAsync();
        var lastChange = order.StatusChangedAt;
        Assert.Equal(order.PlacedAt, lastChange);

        foreach (var next in new[] { OrderStatus.Preparing, OrderStatus.OutForDelivery, OrderStatus.Delivered })
        {
            var moved = await QuickBiteClient.Ok<OrderResponse>(await _api.AdvanceAsync(order.Id, next));
            Assert.Equal(next, moved.Status);
            Assert.True(moved.StatusChangedAt > lastChange);                                       // AC4
            Assert.Equal(order.PlacedAt, moved.PlacedAt);
            lastChange = moved.StatusChangedAt;
        }

        // Money never moves while the order is worked on.
        var final = await _api.GetAsync<OrderResponse>($"/api/orders/{order.Id}");
        Assert.Equal((order.Subtotal, order.DeliveryFee, order.Total), (final.Subtotal, final.DeliveryFee, final.Total));
    }

    [Theory]
    [InlineData(OrderStatus.OutForDelivery)]   // skip
    [InlineData(OrderStatus.Delivered)]        // skip two
    [InlineData(OrderStatus.Placed)]           // same / backwards
    [InlineData(OrderStatus.Cancelled)]        // managers do not cancel
    public async Task Skipping_a_step_is_a_409_and_leaves_the_order_untouched(OrderStatus target)
    {
        var (_, order) = await NewOrderAsync();

        var code = await QuickBiteClient.CodeAsync(await _api.AdvanceAsync(order.Id, target), HttpStatusCode.Conflict);

        Assert.Equal("invalid_status_transition", code);
        var after = await _api.GetAsync<OrderResponse>($"/api/orders/{order.Id}");
        Assert.Equal(OrderStatus.Placed, after.Status);
        Assert.Equal(order.StatusChangedAt, after.StatusChangedAt);
    }

    [Fact]
    public async Task Going_backwards_is_a_409()
    {
        var (_, order) = await NewOrderAsync();
        await _api.AdvanceAsync(order.Id, OrderStatus.Preparing);
        await _api.AdvanceAsync(order.Id, OrderStatus.OutForDelivery);

        await QuickBiteClient.AssertStatusAsync(await _api.AdvanceAsync(order.Id, OrderStatus.Preparing), HttpStatusCode.Conflict);
        await QuickBiteClient.AssertStatusAsync(await _api.AdvanceAsync(order.Id, OrderStatus.Placed), HttpStatusCode.Conflict);
        await QuickBiteClient.AssertStatusAsync(await _api.AdvanceAsync(order.Id, OrderStatus.OutForDelivery), HttpStatusCode.Conflict); // same status again
    }

    [Fact]
    public async Task A_delivered_order_cannot_change_any_more()
    {
        var (_, order) = await NewOrderAsync();
        foreach (var next in new[] { OrderStatus.Preparing, OrderStatus.OutForDelivery, OrderStatus.Delivered })
            await _api.AdvanceAsync(order.Id, next);

        foreach (var target in Enum.GetValues<OrderStatus>())
            Assert.Equal("order_status_final", await QuickBiteClient.CodeAsync(await _api.AdvanceAsync(order.Id, target), HttpStatusCode.Conflict));
        await QuickBiteClient.AssertStatusAsync(await _api.CancelAsync(order.Id), HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task A_cancelled_order_cannot_change_any_more()
    {
        var (_, order) = await NewOrderAsync();
        await _api.CancelAsync(order.Id);

        foreach (var target in Enum.GetValues<OrderStatus>())
            Assert.Equal("order_status_final", await QuickBiteClient.CodeAsync(await _api.AdvanceAsync(order.Id, target), HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Status_changes_validate_the_request_and_the_order()
    {
        var (_, order) = await NewOrderAsync();

        await QuickBiteClient.AssertStatusAsync(await _api.PatchAsync($"/api/orders/{order.Id}/status", new { }), HttpStatusCode.BadRequest);
        await QuickBiteClient.AssertStatusAsync(await _api.PatchAsync($"/api/orders/{order.Id}/status", new { status = "Shipped" }), HttpStatusCode.BadRequest);
        await QuickBiteClient.AssertStatusAsync(await _api.PatchAsync($"/api/orders/{order.Id}/status", new { status = 2 }), HttpStatusCode.BadRequest);
        await QuickBiteClient.AssertStatusAsync(await _api.AdvanceAsync(999999, OrderStatus.Preparing), HttpStatusCode.NotFound);
    }

    // ---------------- US-14
    [Fact]
    public async Task A_Placed_order_can_be_cancelled()
    {
        var (_, order) = await NewOrderAsync();

        var cancelled = await QuickBiteClient.Ok<OrderResponse>(await _api.CancelAsync(order.Id));

        Assert.Equal(OrderStatus.Cancelled, cancelled.Status);
        Assert.Equal(OrderStatus.Cancelled, (await _api.GetAsync<OrderResponse>($"/api/orders/{order.Id}")).Status);
    }

    [Theory]
    [InlineData(OrderStatus.Preparing)]
    [InlineData(OrderStatus.OutForDelivery)]
    [InlineData(OrderStatus.Delivered)]
    public async Task Cancelling_after_the_restaurant_started_is_a_409_that_explains_why(OrderStatus reached)
    {
        var (_, order) = await NewOrderAsync();
        foreach (var step in new[] { OrderStatus.Preparing, OrderStatus.OutForDelivery, OrderStatus.Delivered })
        {
            await _api.AdvanceAsync(order.Id, step);
            if (step == reached) break;
        }

        var problem = await QuickBiteClient.ProblemAsync(await _api.CancelAsync(order.Id), HttpStatusCode.Conflict);

        Assert.Equal("order_not_cancellable", problem.GetProperty("code").GetString());
        Assert.Contains(reached.ToString(), problem.GetProperty("detail").GetString());
        Assert.Equal(reached, (await _api.GetAsync<OrderResponse>($"/api/orders/{order.Id}")).Status);
    }

    [Fact]
    public async Task Cancelling_twice_is_a_409_and_cancelling_an_unknown_order_a_404()
    {
        var (_, order) = await NewOrderAsync();
        await _api.CancelAsync(order.Id);

        await QuickBiteClient.AssertStatusAsync(await _api.CancelAsync(order.Id), HttpStatusCode.Conflict);
        await QuickBiteClient.AssertStatusAsync(await _api.CancelAsync(999999), HttpStatusCode.NotFound);
    }

    // ---------------- Figure 4 end to end
    [Fact]
    public async Task Figure_4_journey_with_a_late_cancellation_refused()
    {
        var (_, order) = await NewOrderAsync();                                                    // 1-2 place, status Placed
        await QuickBiteClient.Ok<OrderResponse>(await _api.AdvanceAsync(order.Id, OrderStatus.Preparing));        // 3-4
        await QuickBiteClient.AssertStatusAsync(await _api.CancelAsync(order.Id), HttpStatusCode.Conflict);       // 5-6
        await QuickBiteClient.Ok<OrderResponse>(await _api.AdvanceAsync(order.Id, OrderStatus.OutForDelivery));   // 7-8
        await QuickBiteClient.Ok<OrderResponse>(await _api.AdvanceAsync(order.Id, OrderStatus.Delivered));        // 9-10

        Assert.Equal(OrderStatus.Delivered, (await _api.GetAsync<OrderResponse>($"/api/orders/{order.Id}")).Status); // 11-12
    }

    // ---------------- concurrency
    [Fact]
    public async Task When_customer_and_manager_act_at_the_same_instant_exactly_one_wins()
    {
        for (var round = 0; round < 8; round++)
        {
            var (_, order) = await NewOrderAsync();

            var cancel = _api.CancelAsync(order.Id);
            var advance = _api.AdvanceAsync(order.Id, OrderStatus.Preparing);
            var responses = await Task.WhenAll(cancel, advance);

            // Never both (a lost update) and never a 500: one 200 and one 409.
            Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.OK));
            Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
            var expected = responses[0].StatusCode == HttpStatusCode.OK ? OrderStatus.Cancelled : OrderStatus.Preparing;
            Assert.Equal(expected, (await _api.GetAsync<OrderResponse>($"/api/orders/{order.Id}")).Status);
        }
    }

    [Fact]
    public async Task Two_managers_advancing_the_same_order_cannot_both_succeed()
    {
        var (_, order) = await NewOrderAsync();

        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => _api.AdvanceAsync(order.Id, OrderStatus.Preparing)));

        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.Equal(5, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
    }

    // ---------------- US-12
    [Fact]
    public async Task History_is_newest_first_one_page_at_a_time_with_summaries_only()
    {
        var restaurant = await _api.NewRestaurantAsync(name: "Spice Route");
        var customer = await _api.NewCustomerAsync();
        var a = await _api.NewDishAsync(restaurant.Id, price: 100m);
        var b = await _api.NewDishAsync(restaurant.Id, price: 450m);

        var ids = new List<int>();
        for (var i = 0; i < 5; i++)
            ids.Add((await _api.PlaceAsync(customer.Id, restaurant.Id, i % 2 == 0 ? new[] { (a.Id, 1) } : new[] { (a.Id, 1), (b.Id, 1) })).Id);

        var page1 = await _api.GetAsync<PagedResult<OrderSummaryResponse>>($"/api/customers/{customer.Id}/orders?pageSize=2");
        var page3 = await _api.GetAsync<PagedResult<OrderSummaryResponse>>($"/api/customers/{customer.Id}/orders?pageSize=2&page=3");

        Assert.Equal(new[] { ids[4], ids[3] }, page1.Items.Select(o => o.Id));                     // newest first
        Assert.Equal(new[] { ids[0] }, page3.Items.Select(o => o.Id));
        Assert.Equal((5, 3), (page1.TotalCount, page1.TotalPages));
        Assert.True(page1.Items[0].PlacedAt > page1.Items[1].PlacedAt);
        var newest = page1.Items[0];                                                               // ids[4]: one dish, 100 + 40 fee
        Assert.Equal(("Spice Route", 1, 140m, OrderStatus.Placed), (newest.RestaurantName, newest.DishCount, newest.Total, newest.Status));
        Assert.Equal(2, page1.Items[1].DishCount);                                                 // ids[3]: two dishes
        Assert.Equal(550m, page1.Items[1].Total);                                                  // 550 subtotal, free delivery
    }

    [Fact]
    public async Task History_can_be_filtered_by_status()
    {
        var s = await _api.NewScenarioAsync();
        var placed = await _api.PlaceAsync(s.Customer.Id, s.Restaurant.Id, (s.Tikka.Id, 1));
        var preparing = await _api.PlaceAsync(s.Customer.Id, s.Restaurant.Id, (s.Tikka.Id, 1));
        var cancelled = await _api.PlaceAsync(s.Customer.Id, s.Restaurant.Id, (s.Tikka.Id, 1));
        await _api.AdvanceAsync(preparing.Id, OrderStatus.Preparing);
        await _api.CancelAsync(cancelled.Id);

        async Task<int[]> Ids(string status) =>
            (await _api.GetAsync<PagedResult<OrderSummaryResponse>>($"/api/customers/{s.Customer.Id}/orders?status={status}")).Items.Select(o => o.Id).ToArray();

        Assert.Equal(new[] { placed.Id }, await Ids("Placed"));
        Assert.Equal(new[] { preparing.Id }, await Ids("Preparing"));
        Assert.Equal(new[] { cancelled.Id }, await Ids("Cancelled"));
        Assert.Empty(await Ids("Delivered"));
        await QuickBiteClient.AssertStatusAsync(await _api.GetAsync($"/api/customers/{s.Customer.Id}/orders?status=Shipped"), HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task History_only_contains_the_customers_own_orders()
    {
        var s = await _api.NewScenarioAsync();
        var other = await _api.NewCustomerAsync();
        await _api.PlaceAsync(s.Customer.Id, s.Restaurant.Id, (s.Tikka.Id, 1));
        await _api.PlaceAsync(other.Id, s.Restaurant.Id, (s.Tikka.Id, 1));

        Assert.Equal(1, (await _api.GetAsync<PagedResult<OrderSummaryResponse>>($"/api/customers/{s.Customer.Id}/orders")).TotalCount);
    }

    [Fact]
    public async Task History_of_an_unknown_customer_is_a_404_but_a_customer_without_orders_gets_an_empty_list()
    {
        var customer = await _api.NewCustomerAsync();

        await QuickBiteClient.AssertStatusAsync(await _api.GetAsync("/api/customers/999999/orders"), HttpStatusCode.NotFound);
        var empty = await _api.GetAsync<PagedResult<OrderSummaryResponse>>($"/api/customers/{customer.Id}/orders");

        Assert.Empty(empty.Items);
        Assert.Equal(0, empty.TotalCount);
    }
}
