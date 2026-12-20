using QuickBite.Domain.Exceptions;
using QuickBite.Domain.Orders;
using QuickBite.Domain.Orders.Events;

namespace QuickBite.UnitTests.Domain;

/// <summary>What the Order aggregate records. Nothing is published here: that happens after the commit.</summary>
public class DomainEventTests
{
    private static Order NewOrder()
    {
        var restaurant = TestData.OpenRestaurant();
        return Order.Place(1, restaurant, [TestData.Line(1, 2)], [TestData.Dish(1, restaurant.Id)], TestData.DefaultFee, TestData.Now)
            .WithId(42);
    }

    [Fact]
    public void Placing_an_order_records_OrderPlaced()
    {
        var order = NewOrder();

        var placed = Assert.IsType<OrderPlaced>(Assert.Single(order.DomainEvents));
        Assert.Same(order, placed.Order);
        Assert.Equal(TestData.Now, placed.OccurredOn);
    }

    [Fact]
    public void Advancing_records_OrderStatusChanged_with_both_statuses()
    {
        var order = NewOrder();
        order.ClearDomainEvents();
        var later = TestData.Now.AddMinutes(5);

        order.AdvanceTo(OrderStatus.Preparing, later);

        var changed = Assert.IsType<OrderStatusChanged>(Assert.Single(order.DomainEvents));
        Assert.Equal((OrderStatus.Placed, OrderStatus.Preparing), (changed.Previous, changed.Current));
        Assert.Equal(later, changed.OccurredOn);
    }

    [Fact]
    public void Cancelling_records_a_status_change_and_the_cancellation_with_its_reason()
    {
        var order = NewOrder();
        order.ClearDomainEvents();

        order.Cancel("  changed my mind ", TestData.Now);

        Assert.Collection(order.DomainEvents,
            e => Assert.Equal((OrderStatus.Placed, OrderStatus.Cancelled),
                (Assert.IsType<OrderStatusChanged>(e).Previous, Assert.IsType<OrderStatusChanged>(e).Current)),
            e => Assert.Equal("changed my mind", Assert.IsType<OrderCancelled>(e).Reason));
    }

    [Fact]
    public void A_rejected_change_records_nothing()
    {
        var order = NewOrder();
        order.ClearDomainEvents();

        Assert.Throws<ConflictException>(() => order.AdvanceTo(OrderStatus.Delivered, TestData.Now));   // skips two steps
        Assert.Throws<ConflictException>(() => order.AdvanceTo(OrderStatus.Cancelled, TestData.Now));   // managers cannot cancel
        order.AdvanceTo(OrderStatus.Preparing, TestData.Now);
        order.ClearDomainEvents();
        Assert.Throws<ConflictException>(() => order.Cancel("too late", TestData.Now));

        Assert.Empty(order.DomainEvents);
    }

    [Fact]
    public void A_rejected_placement_creates_no_order_and_so_no_event()
    {
        var closed = TestData.ClosedRestaurant();

        Assert.Throws<RestaurantClosedException>(
            () => Order.Place(1, closed, [TestData.Line(1, 1)], [TestData.Dish(1, closed.Id)], TestData.DefaultFee, TestData.Now));
    }

    [Fact]
    public void Events_can_be_taken_once_and_cleared()
    {
        var order = NewOrder();
        Assert.NotEmpty(order.DomainEvents);

        order.ClearDomainEvents();

        Assert.Empty(order.DomainEvents);
    }

    [Fact]
    public void The_events_list_is_a_read_only_view()
    {
        var order = NewOrder();

        Assert.IsNotType<List<QuickBite.Domain.Common.IDomainEvent>>(order.DomainEvents);
        Assert.Throws<NotSupportedException>(() => ((ICollection<QuickBite.Domain.Common.IDomainEvent>)order.DomainEvents).Clear());
    }
}
