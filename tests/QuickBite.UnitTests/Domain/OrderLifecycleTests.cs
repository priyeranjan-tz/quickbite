using QuickBite.Domain.Entities;
using QuickBite.Domain.Enums;
using QuickBite.Domain.Exceptions;

namespace QuickBite.UnitTests.Domain;

public class OrderLifecycleTests
{
    private static readonly DateTimeOffset Later = TestData.Now.AddMinutes(15);

    private static Order NewOrder()
    {
        var restaurant = TestData.OpenRestaurant();
        return Order.Place(1, restaurant, [new(1, 1)], [TestData.Dish(1, restaurant.Id)], TestData.DefaultFee, TestData.Now)
            .WithId(42);
    }

    /// <summary>Walk a new order forward until it has the wanted (non-cancelled) status.</summary>
    private static Order OrderIn(OrderStatus status)
    {
        var order = NewOrder();
        if (status == OrderStatus.Cancelled)
        {
            order.Cancel("changed my mind", TestData.Now);
            return order;
        }

        while (order.Status != status)
            order.AdvanceTo(Order.NextStatus(order.Status)!.Value, TestData.Now);
        return order;
    }

    public static TheoryData<OrderStatus, OrderStatus> AllPairs()
    {
        var data = new TheoryData<OrderStatus, OrderStatus>();
        foreach (var from in Enum.GetValues<OrderStatus>())
            foreach (var to in Enum.GetValues<OrderStatus>())
                data.Add(from, to);
        return data;
    }

    // Figure 3 as a truth table: the manager can only ever make these three moves.
    [Theory, MemberData(nameof(AllPairs))]
    public void Manager_can_only_move_one_step_forward(OrderStatus from, OrderStatus to)
    {
        var order = OrderIn(from);
        var allowed = (from, to) is
            (OrderStatus.Placed, OrderStatus.Preparing) or
            (OrderStatus.Preparing, OrderStatus.OutForDelivery) or
            (OrderStatus.OutForDelivery, OrderStatus.Delivered);

        if (allowed)
        {
            order.AdvanceTo(to, Later);
            Assert.Equal(to, order.Status);
        }
        else
        {
            var ex = Assert.Throws<ConflictException>(() => order.AdvanceTo(to, Later));
            Assert.Equal(from, order.Status); // a rejected change leaves the order untouched
            Assert.Contains(from.ToString(), ex.Message);
        }
    }

    [Fact]
    public void Time_of_the_last_status_change_is_recorded()
    {
        var order = NewOrder();
        Assert.Equal(TestData.Now, order.StatusChangedAt);

        order.AdvanceTo(OrderStatus.Preparing, Later);

        Assert.Equal(Later, order.StatusChangedAt);
        Assert.Equal(TestData.Now, order.PlacedAt); // placement time never moves
    }

    [Fact]
    public void A_rejected_change_does_not_touch_the_timestamp()
    {
        var order = NewOrder();
        Assert.Throws<ConflictException>(() => order.AdvanceTo(OrderStatus.Delivered, Later));
        Assert.Equal(TestData.Now, order.StatusChangedAt);
    }

    [Theory]
    [InlineData(OrderStatus.Delivered)]
    [InlineData(OrderStatus.Cancelled)]
    public void Final_statuses_cannot_change(OrderStatus final)
    {
        var order = OrderIn(final);

        var ex = Assert.Throws<ConflictException>(() => order.AdvanceTo(OrderStatus.Preparing, Later));

        Assert.Equal("order_status_final", ex.Code);
        Assert.Equal(final, order.Status);
    }

    [Fact]
    public void Customer_can_cancel_a_Placed_order()
    {
        var order = NewOrder();

        order.Cancel("changed my mind", Later);

        Assert.Equal(OrderStatus.Cancelled, order.Status);
        Assert.Equal(Later, order.StatusChangedAt);
    }

    // ---------------- US-16
    [Fact]
    public void Cancelling_stores_the_trimmed_reason_and_the_time_of_cancellation()
    {
        var order = NewOrder();
        Assert.Null(order.CancellationReason);
        Assert.Null(order.CancelledAt);

        order.Cancel("  Ordered by mistake  ", Later);

        Assert.Equal("Ordered by mistake", order.CancellationReason);
        Assert.Equal(Later, order.CancelledAt);
    }

    [Fact]
    public void A_reason_of_exactly_250_characters_is_accepted()
    {
        var order = NewOrder();
        order.Cancel(new string('r', Order.CancellationReasonMaxLength), Later);
        Assert.Equal(250, order.CancellationReason!.Length);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Cancelling_without_a_reason_is_refused_and_changes_nothing(string? reason)
    {
        var order = NewOrder();

        Assert.ThrowsAny<ArgumentException>(() => order.Cancel(reason!, Later));

        Assert.Equal(OrderStatus.Placed, order.Status);
        Assert.Null(order.CancelledAt);
    }

    [Fact]
    public void A_reason_over_250_characters_is_refused_and_changes_nothing()
    {
        var order = NewOrder();

        Assert.Throws<ArgumentOutOfRangeException>(() => order.Cancel(new string('r', 251), Later));

        Assert.Equal(OrderStatus.Placed, order.Status);
        Assert.Null(order.CancellationReason);
    }

    [Theory]
    [InlineData(OrderStatus.Preparing)]
    [InlineData(OrderStatus.Delivered)]
    public void A_refused_cancellation_does_not_record_a_reason(OrderStatus status)
    {
        var order = OrderIn(status);

        Assert.Throws<ConflictException>(() => order.Cancel("too late", Later));

        Assert.Null(order.CancellationReason);
        Assert.Null(order.CancelledAt);
    }

    [Fact]
    public void Orders_that_are_never_cancelled_carry_no_cancellation_data()
    {
        var order = OrderIn(OrderStatus.Delivered);
        Assert.Null(order.CancellationReason);
        Assert.Null(order.CancelledAt);
    }

    [Theory]
    [InlineData(OrderStatus.Preparing)]
    [InlineData(OrderStatus.OutForDelivery)]
    [InlineData(OrderStatus.Delivered)]
    [InlineData(OrderStatus.Cancelled)]
    public void Cancelling_after_Placed_is_a_conflict_that_says_why(OrderStatus status)
    {
        var order = OrderIn(status);

        var ex = Assert.Throws<ConflictException>(() => order.Cancel("changed my mind", Later));

        Assert.Equal("order_not_cancellable", ex.Code);
        Assert.Contains(status.ToString(), ex.Message);
        Assert.Equal(status, order.Status);
    }
}
