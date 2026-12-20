using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using QuickBite.Application.Abstractions;
using QuickBite.Application.Menu;
using QuickBite.Application.Orders;
using QuickBite.Domain.Customers;
using QuickBite.Domain.Orders;
using QuickBite.Domain.Orders.Events;
using QuickBite.Domain.Restaurants;
using QuickBite.Domain.SharedKernel;

namespace QuickBite.UnitTests.Application;

/// <summary>Domain events reach their handlers after the commit, with the id the "database" assigned.</summary>
public class EventHandlerTests
{
    private sealed record Fixture(TestApp App, int CustomerId, int RestaurantId, int DishId) : IDisposable
    {
        public void Dispose() => App.Dispose();

        public PlaceOrderRequest Order(int quantity = 1) => new()
        {
            CustomerId = CustomerId,
            RestaurantId = RestaurantId,
            Items = [new OrderItemRequest { DishId = DishId, Quantity = quantity }]
        };
    }

    private static Fixture Create(Action<IServiceCollection>? configureServices = null)
    {
        var app = new TestApp(configureServices: configureServices);
        var restaurant = Restaurant.Onboard("Spice Route", "Pune", TestData.Now);
        restaurant.SetOpen(true);
        app.Store.Seed(restaurant);
        var customer = app.Store.Seed(Customer.SignUp("Asha", Email.Create("asha@example.com"), "9876543210", TestData.Now));
        var dish = app.Store.Seed(TestData.Dish(0, restaurant.Id, price: 280m));
        return new Fixture(app, customer.Id, restaurant.Id, dish.Id);
    }

    private static IEnumerable<LogEntry> Matching(TestApp app, string text)
        => app.Logs.Entries.Where(e => e.Message.Contains(text, StringComparison.Ordinal));

    [Fact]
    public async Task Placing_an_order_logs_OrderPlaced_once_with_structured_values()
    {
        using var f = Create();

        var order = await f.App.Get<PlaceOrderHandler>().HandleAsync(f.Order(quantity: 2), default);

        var log = Assert.Single(Matching(f.App, "placed by customer"));
        Assert.Equal(LogLevel.Information, log.Level);
        Assert.StartsWith("Order {OrderId} placed by customer {CustomerId}", log.Template);   // a template, not an interpolated string
        Assert.Equal(order.Id, log.Properties["OrderId"]);                                       // the id exists: logged after the save
        Assert.Equal(f.CustomerId, log.Properties["CustomerId"]);
        Assert.Equal(f.RestaurantId, log.Properties["RestaurantId"]);
        Assert.Equal(1, log.Properties["DishCount"]);
        Assert.Equal(560m, log.Properties["Subtotal"]);
        Assert.Equal(0m, log.Properties["DeliveryFee"]);
        Assert.Equal(560m, log.Properties["Total"]);
    }

    [Fact]
    public async Task A_status_change_logs_previous_and_new_status()
    {
        using var f = Create();
        var order = await f.App.Get<PlaceOrderHandler>().HandleAsync(f.Order(), default);

        await f.App.Get<AdvanceOrderStatusHandler>().HandleAsync(order.Id, OrderStatus.Preparing, default);

        var log = Assert.Single(Matching(f.App, "status changed"));
        Assert.Equal("Order {OrderId} status changed from {PreviousStatus} to {NewStatus}", log.Template);
        Assert.Equal(order.Id, log.Properties["OrderId"]);
        Assert.Equal(OrderStatus.Placed, log.Properties["PreviousStatus"]);
        Assert.Equal(OrderStatus.Preparing, log.Properties["NewStatus"]);
    }

    [Fact]
    public async Task Cancelling_logs_the_status_change_and_the_cancellation()
    {
        using var f = Create();
        var order = await f.App.Get<PlaceOrderHandler>().HandleAsync(f.Order(), default);

        await f.App.Get<CancelOrderHandler>().HandleAsync(order.Id, "changed my mind", default);

        var change = Assert.Single(Matching(f.App, "status changed"));
        Assert.Equal(OrderStatus.Cancelled, change.Properties["NewStatus"]);
        var cancelled = Assert.Single(Matching(f.App, "cancelled by customer"));
        Assert.Equal(f.CustomerId, cancelled.Properties["CustomerId"]);
    }

    [Fact]
    public async Task A_rejected_use_case_publishes_nothing()
    {
        using var f = Create();
        var order = await f.App.Get<PlaceOrderHandler>().HandleAsync(f.Order(), default);
        var before = f.App.Logs.Entries.Count;

        await Assert.ThrowsAsync<QuickBite.Domain.Exceptions.ConflictException>(
            () => f.App.Get<AdvanceOrderStatusHandler>().HandleAsync(order.Id, OrderStatus.Delivered, default));   // skips steps

        Assert.Equal(before, f.App.Logs.Entries.Count);
    }

    [Fact]
    public async Task An_event_is_published_once_even_if_later_saves_happen_in_the_same_scope()
    {
        using var f = Create();
        await f.App.Get<PlaceOrderHandler>().HandleAsync(f.Order(), default);

        // Two more commits in the same scope: the already-published OrderPlaced must not come out again.
        await f.App.Get<SetDishAvailabilityHandler>().HandleAsync(f.RestaurantId, f.DishId, false, default);
        await f.App.Get<SetDishAvailabilityHandler>().HandleAsync(f.RestaurantId, f.DishId, true, default);

        Assert.Single(Matching(f.App, "placed by customer"));
    }

    private sealed class BrokenOrderPlacedHandler : IDomainEventHandler<OrderPlaced>
    {
        public Task HandleAsync(OrderPlaced domainEvent, CancellationToken cancellationToken)
            => throw new InvalidOperationException("the notification service is down");
    }

    [Fact]
    public async Task A_failing_event_handler_is_logged_and_does_not_undo_or_fail_the_committed_order()
    {
        using var f = Create(services => services.AddScoped<IDomainEventHandler<OrderPlaced>, BrokenOrderPlacedHandler>());

        var order = await f.App.Get<PlaceOrderHandler>().HandleAsync(f.Order(), default);   // must not throw

        Assert.Single(f.App.Store.Orders);                                                   // the order is saved
        Assert.True(order.Id > 0);
        var error = Assert.Single(f.App.Logs.Entries, e => e.Level == LogLevel.Error);
        Assert.IsType<InvalidOperationException>(error.Exception);
        Assert.Equal("BrokenOrderPlacedHandler", error.Properties["Handler"]);
        Assert.Equal("OrderPlaced", error.Properties["DomainEvent"]);
        Assert.Single(Matching(f.App, "placed by customer"));                                // the other handler still ran
    }

    [Fact]
    public void Every_domain_event_has_a_handler_registered()
    {
        using var f = Create();
        var eventTypes = typeof(OrderPlaced).Assembly.GetTypes()
            .Where(t => typeof(QuickBite.Domain.Common.IDomainEvent).IsAssignableFrom(t) && t is { IsClass: true, IsAbstract: false });

        foreach (var eventType in eventTypes)
        {
            var handlerType = typeof(IDomainEventHandler<>).MakeGenericType(eventType);
            Assert.True(f.App.Get<IServiceProvider>().GetServices(handlerType).Any(), $"No handler registered for {eventType.Name}.");
        }
    }
}
