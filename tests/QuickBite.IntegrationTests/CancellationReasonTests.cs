using System.Net;
using System.Text;
using QuickBite.Application.Common;
using QuickBite.Application.Orders;
using QuickBite.Domain.Menu;
using QuickBite.Domain.Orders;
using QuickBite.IntegrationTests.Infrastructure;

namespace QuickBite.IntegrationTests;

/// <summary>US-16.</summary>
[Collection(ApiCollection.Name)]
public class CancellationReasonTests
{
    private readonly QuickBiteClient _api;

    public CancellationReasonTests(ApiFactory factory) => _api = new QuickBiteClient(factory.CreateApiClient());

    private async Task<(Scenario S, OrderResponse Order)> NewOrderAsync()
    {
        var s = await _api.NewScenarioAsync();
        return (s, await _api.PlaceAsync(s.Customer.Id, s.Restaurant.Id, (s.Tikka.Id, 1)));
    }

    [Fact]
    public async Task The_reason_and_the_time_of_cancellation_are_stored_and_shown_in_the_order_details()
    {
        var (_, order) = await NewOrderAsync();
        var before = DateTimeOffset.UtcNow.AddMinutes(-1);

        var cancelled = await QuickBiteClient.Ok<OrderResponse>(await _api.CancelAsync(order.Id, "Ordered the wrong dish"));
        var viewed = await _api.GetAsync<OrderResponse>($"/api/orders/{order.Id}");

        Assert.Equal(OrderStatus.Cancelled, viewed.Status);
        Assert.Equal("Ordered the wrong dish", viewed.CancellationReason);                    // AC2 + AC3
        Assert.NotNull(viewed.CancelledAt);
        Assert.True(viewed.CancelledAt > before);
        Assert.Equal(cancelled.CancelledAt, viewed.CancelledAt);
        Assert.Equal(viewed.CancelledAt, viewed.StatusChangedAt);
        Assert.Equal((order.Subtotal, order.DeliveryFee, order.Total), (viewed.Subtotal, viewed.DeliveryFee, viewed.Total)); // money never changes
    }

    [Fact]
    public async Task Orders_that_are_not_cancelled_show_no_reason_or_time()
    {
        var (_, order) = await NewOrderAsync();

        Assert.Null(order.CancellationReason);
        Assert.Null(order.CancelledAt);
        var preparing = await QuickBiteClient.Ok<OrderResponse>(await _api.AdvanceAsync(order.Id, OrderStatus.Preparing));
        Assert.Null(preparing.CancellationReason);
        Assert.Null(preparing.CancelledAt);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Cancelling_with_a_blank_reason_is_a_400_and_the_order_stays_Placed(string reason)
    {
        var (_, order) = await NewOrderAsync();

        await QuickBiteClient.AssertStatusAsync(await _api.CancelAsync(order.Id, reason), HttpStatusCode.BadRequest);

        Assert.Equal(OrderStatus.Placed, (await _api.GetAsync<OrderResponse>($"/api/orders/{order.Id}")).Status);
    }

    [Fact]
    public async Task Cancelling_without_a_reason_property_or_without_any_body_is_a_400()
    {
        var (_, order) = await NewOrderAsync();
        var url = $"/api/orders/{order.Id}/cancel";

        await QuickBiteClient.AssertStatusAsync(await _api.PostAsync(url, new { }), HttpStatusCode.BadRequest);                  // {}
        await QuickBiteClient.AssertStatusAsync(await _api.PostAsync(url, new { reason = (string?)null }), HttpStatusCode.BadRequest);
        await QuickBiteClient.AssertStatusAsync(await _api.Http.PostAsync(url, content: null), HttpStatusCode.BadRequest);      // what a Sprint 1 client sends
        await QuickBiteClient.AssertStatusAsync(
            await _api.Http.PostAsync(url, new StringContent("", Encoding.UTF8, "application/json")), HttpStatusCode.BadRequest);

        Assert.Equal(OrderStatus.Placed, (await _api.GetAsync<OrderResponse>($"/api/orders/{order.Id}")).Status);
    }

    [Fact]
    public async Task Reason_limit_is_250_characters()
    {
        var (_, ok) = await NewOrderAsync();
        var (_, tooLong) = await NewOrderAsync();

        var accepted = await QuickBiteClient.Ok<OrderResponse>(await _api.CancelAsync(ok.Id, new string('r', 250)));
        await QuickBiteClient.AssertStatusAsync(await _api.CancelAsync(tooLong.Id, new string('r', 251)), HttpStatusCode.BadRequest);

        Assert.Equal(250, accepted.CancellationReason!.Length);
        Assert.Equal(OrderStatus.Placed, (await _api.GetAsync<OrderResponse>($"/api/orders/{tooLong.Id}")).Status);
    }

    [Fact]
    public async Task Surrounding_whitespace_is_trimmed_and_unicode_reasons_survive()
    {
        var (_, order) = await NewOrderAsync();

        var cancelled = await QuickBiteClient.Ok<OrderResponse>(await _api.CancelAsync(order.Id, "  बहुत देर हो गई — too slow 🍕  "));

        Assert.Equal("बहुत देर हो गई — too slow 🍕", cancelled.CancellationReason);
    }

    [Fact]
    public async Task A_refused_cancellation_stores_no_reason()
    {
        var (_, order) = await NewOrderAsync();
        await _api.AdvanceAsync(order.Id, OrderStatus.Preparing);

        var problem = await QuickBiteClient.ProblemAsync(await _api.CancelAsync(order.Id, "Too late, but I try"), HttpStatusCode.Conflict);

        Assert.Equal("order_not_cancellable", problem.GetProperty("code").GetString());
        var after = await _api.GetAsync<OrderResponse>($"/api/orders/{order.Id}");
        Assert.Equal(OrderStatus.Preparing, after.Status);
        Assert.Null(after.CancellationReason);
        Assert.Null(after.CancelledAt);
    }

    [Fact]
    public async Task Cancelling_twice_keeps_the_first_reason()
    {
        var (_, order) = await NewOrderAsync();
        var first = await QuickBiteClient.Ok<OrderResponse>(await _api.CancelAsync(order.Id, "First reason"));

        await QuickBiteClient.AssertStatusAsync(await _api.CancelAsync(order.Id, "Second reason"), HttpStatusCode.Conflict);

        var after = await _api.GetAsync<OrderResponse>($"/api/orders/{order.Id}");
        Assert.Equal("First reason", after.CancellationReason);
        Assert.Equal(first.CancelledAt, after.CancelledAt);
    }

    [Fact]
    public async Task An_unknown_order_is_still_a_404_when_the_reason_is_valid()
        => await QuickBiteClient.AssertStatusAsync(await _api.CancelAsync(999999, "Whatever"), HttpStatusCode.NotFound);

    [Fact]
    public async Task Cancelled_orders_appear_in_history_with_their_status()
    {
        var (s, order) = await NewOrderAsync();
        await _api.CancelAsync(order.Id, "Changed my mind");

        var history = await _api.GetAsync<PagedResult<OrderSummaryResponse>>($"/api/customers/{s.Customer.Id}/orders?status=Cancelled");

        Assert.Equal(order.Id, Assert.Single(history.Items).Id);
    }
}
