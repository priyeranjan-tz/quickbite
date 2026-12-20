using QuickBite.Application.Common;
using QuickBite.Application.Customers;
using QuickBite.Application.Menu;
using QuickBite.Application.Orders;
using QuickBite.Application.Restaurants;
using QuickBite.Domain.Customers;
using QuickBite.Domain.Exceptions;
using QuickBite.Domain.Menu;
using QuickBite.Domain.Orders;
using QuickBite.Domain.Restaurants;
using QuickBite.Domain.SharedKernel;

namespace QuickBite.UnitTests.Application;

// Use-case tests: the real handlers against fakes of the ports (no database, no EF Core). They check that each
// use case loads, delegates to the aggregate, commits and answers correctly. The business rules themselves are
// tested in the Domain tests, and query behaviour (filter, sort, page) in the integration tests on PostgreSQL.

public class RestaurantHandlerTests
{
    [Fact]
    public async Task New_restaurant_starts_closed_and_records_when_it_joined()
    {
        using var app = new TestApp();

        var created = await app.Get<OnboardRestaurantHandler>()
            .HandleAsync(new CreateRestaurantRequest { Name = "  Spice Route ", City = " Pune " }, default);

        Assert.False(created.IsOpen);
        Assert.Equal("Spice Route", created.Name);
        Assert.Equal("Pune", created.City);
        Assert.Equal(TestData.Now, created.JoinedAt);
        Assert.True(created.Id > 0);
        Assert.Single(app.Store.Restaurants);
    }

    [Fact]
    public async Task Unknown_restaurant_is_not_found()
    {
        using var app = new TestApp();

        await Assert.ThrowsAsync<NotFoundException>(() => app.Get<GetRestaurantHandler>().HandleAsync(404, default));
    }

    [Fact]
    public async Task A_restaurant_can_be_opened_and_closed()
    {
        using var app = new TestApp();
        var restaurant = app.Store.Seed(Restaurant.Onboard("R", "Pune", TestData.Now));
        var setOpenStatus = app.Get<SetRestaurantOpenStatusHandler>();

        var opened = await setOpenStatus.HandleAsync(restaurant.Id, true, default);
        var closed = await setOpenStatus.HandleAsync(restaurant.Id, false, default);

        Assert.True(opened.IsOpen);
        Assert.False(closed.IsOpen);
    }

    [Fact]
    public async Task Changing_the_open_state_of_an_unknown_restaurant_is_not_found()
    {
        using var app = new TestApp();

        await Assert.ThrowsAsync<NotFoundException>(() => app.Get<SetRestaurantOpenStatusHandler>().HandleAsync(404, true, default));
    }

    [Fact]
    public async Task Closing_a_restaurant_does_not_touch_existing_orders()
    {
        using var app = new TestApp();
        var restaurant = Restaurant.Onboard("R", "Pune", TestData.Now); restaurant.SetOpen(true);
        app.Store.Seed(restaurant);
        var customer = app.Store.Seed(Customer.SignUp("A B", Email.Create("a@b.co"), "9999999999", TestData.Now));
        var dish = app.Store.Seed(TestData.Dish(0, restaurant.Id, price: 50m));
        var order = app.Store.Seed(Order.Place(customer.Id, restaurant, [TestData.Line(dish.Id, 1)], [dish], TestData.DefaultFee, TestData.Now));

        await app.Get<SetRestaurantOpenStatusHandler>().HandleAsync(restaurant.Id, false, default);

        Assert.Equal(OrderStatus.Placed, order.Status);
        Assert.Equal(1, app.Store.Orders.Count);
    }
}

public class MenuHandlerTests
{
    private static (TestApp App, int RestaurantId) Create()
    {
        var app = new TestApp();
        var restaurant = app.Store.Seed(Restaurant.Onboard("R", "Pune", TestData.Now));
        return (app, restaurant.Id);
    }

    private static DishRequest Req(string name = "Dosa", decimal price = 100m, DishCategory category = DishCategory.MainCourse)
        => new() { Name = name, Price = price, Category = category };

    [Fact]
    public async Task New_dish_is_available_by_default()
    {
        var (app, restaurantId) = Create();
        using var _ = app;

        var dish = await app.Get<AddDishHandler>().HandleAsync(restaurantId, Req(), default);

        Assert.True(dish.IsAvailable);
        Assert.Equal(restaurantId, dish.RestaurantId);
        Assert.Equal(100m, dish.Price);
    }

    [Fact]
    public async Task Adding_to_an_unknown_restaurant_is_not_found()
    {
        var (app, _) = Create();
        using var _1 = app;

        await Assert.ThrowsAsync<NotFoundException>(() => app.Get<AddDishHandler>().HandleAsync(999, Req(), default));
    }

    [Fact]
    public async Task Listing_or_viewing_an_unknown_restaurants_menu_is_not_found()
    {
        var (app, _) = Create();
        using var _1 = app;

        await Assert.ThrowsAsync<NotFoundException>(() => app.Get<ListMenuHandler>().HandleAsync(999, new DishListQuery(), default));
        await Assert.ThrowsAsync<NotFoundException>(() => app.Get<GetDishHandler>().HandleAsync(999, 1, default));
    }

    [Fact]
    public async Task Unknown_dish_is_not_found()
    {
        var (app, restaurantId) = Create();
        using var _ = app;

        await Assert.ThrowsAsync<NotFoundException>(() => app.Get<GetDishHandler>().HandleAsync(restaurantId, 12345, default));
    }

    [Fact]
    public async Task Editing_a_dish_changes_its_fields()
    {
        var (app, restaurantId) = Create();
        using var _ = app;
        var dish = await app.Get<AddDishHandler>().HandleAsync(restaurantId, Req("Old", 100m, DishCategory.Starter), default);

        var edited = await app.Get<EditDishHandler>().HandleAsync(restaurantId, dish.Id, Req("New", 150.50m, DishCategory.Dessert), default);

        Assert.Equal("New", edited.Name);
        Assert.Equal(150.50m, edited.Price);
        Assert.Equal(DishCategory.Dessert, edited.Category);
    }

    [Fact]
    public async Task A_dish_cannot_be_edited_through_another_restaurant()
    {
        var (app, restaurantId) = Create();
        using var _ = app;
        var other = app.Store.Seed(Restaurant.Onboard("Other", "Pune", TestData.Now));
        var dish = await app.Get<AddDishHandler>().HandleAsync(restaurantId, Req(), default);

        await Assert.ThrowsAsync<NotFoundException>(
            () => app.Get<EditDishHandler>().HandleAsync(other.Id, dish.Id, Req("Hijack"), default));
        Assert.Equal("Dosa", app.Store.Dishes.Single().Name);
    }

    [Fact]
    public async Task Dishes_can_be_switched_off_and_on_and_are_never_deleted()
    {
        var (app, restaurantId) = Create();
        using var _ = app;
        var dish = await app.Get<AddDishHandler>().HandleAsync(restaurantId, Req(), default);
        var setAvailability = app.Get<SetDishAvailabilityHandler>();

        var off = await setAvailability.HandleAsync(restaurantId, dish.Id, false, default);
        var on = await setAvailability.HandleAsync(restaurantId, dish.Id, true, default);

        Assert.False(off.IsAvailable);
        Assert.True(on.IsAvailable);
        Assert.Single(app.Store.Dishes);
    }

    [Fact]
    public async Task Vegetarian_flag_is_set_when_adding_and_kept_when_an_edit_does_not_mention_it()
    {
        var (app, restaurantId) = Create();
        using var _ = app;
        var dish = await app.Get<AddDishHandler>().HandleAsync(
            restaurantId, new DishRequest { Name = "Dal", Price = 100m, Category = DishCategory.MainCourse, IsVegetarian = true }, default);

        var edited = await app.Get<EditDishHandler>().HandleAsync(restaurantId, dish.Id, Req("Dal Tadka", 110m, DishCategory.MainCourse), default);

        Assert.True(dish.IsVegetarian);
        Assert.True(edited.IsVegetarian);
    }

    [Theory]
    [InlineData("10.999")]   // a fraction of a paisa
    [InlineData("0")]        // not sellable
    [InlineData("10000.01")] // above the cap
    public async Task The_domain_still_refuses_a_price_the_api_validation_would_have_rejected(string price)
    {
        var (app, restaurantId) = Create();
        using var _ = app;

        var ex = await Assert.ThrowsAsync<InvalidValueException>(
            () => app.Get<AddDishHandler>().HandleAsync(restaurantId, Req(price: decimal.Parse(price)), default));

        Assert.Equal("invalid_value", ex.Code);
        Assert.Empty(app.Store.Dishes);
    }
}

public class CustomerHandlerTests
{
    private static SignUpRequest Req(string email = "asha@example.com") => new() { FullName = "Asha Verma", Email = email, Phone = "9876543210" };

    [Fact]
    public async Task Sign_up_records_when_the_customer_joined()
    {
        using var app = new TestApp();

        var created = await app.Get<SignUpCustomerHandler>().HandleAsync(Req(), default);

        Assert.Equal(TestData.Now, created.JoinedAt);
        Assert.Equal("asha@example.com", created.Email);
    }

    [Fact]
    public async Task Sign_up_keeps_the_spelling_the_customer_typed()
    {
        using var app = new TestApp();

        var created = await app.Get<SignUpCustomerHandler>().HandleAsync(Req("  Asha@Example.Com "), default);

        Assert.Equal("Asha@Example.Com", created.Email);
    }

    [Theory]
    [InlineData("asha@example.com")]
    [InlineData("ASHA@EXAMPLE.COM")]
    [InlineData("Asha@Example.Com")]
    [InlineData("  asha@example.com  ")]
    public async Task Registering_the_same_email_in_any_case_is_a_conflict(string again)
    {
        using var app = new TestApp();
        var signUp = app.Get<SignUpCustomerHandler>();
        await signUp.HandleAsync(Req("asha@example.com"), default);

        var ex = await Assert.ThrowsAsync<ConflictException>(() => signUp.HandleAsync(Req(again), default));

        Assert.Equal("duplicate_email", ex.Code);
        Assert.Single(app.Store.Customers);
    }

    [Fact]
    public async Task Different_emails_can_both_register()
    {
        using var app = new TestApp();
        var signUp = app.Get<SignUpCustomerHandler>();
        await signUp.HandleAsync(Req("a@example.com"), default);
        await signUp.HandleAsync(Req("b@example.com"), default);

        Assert.Equal(2, app.Store.Customers.Count);
    }

    [Fact]
    public async Task Unknown_customer_is_not_found()
    {
        using var app = new TestApp();

        await Assert.ThrowsAsync<NotFoundException>(() => app.Get<GetCustomerHandler>().HandleAsync(404, default));
    }
}

public class OrderHandlerTests
{
    private sealed record Fixture(TestApp App, Customer Customer, Restaurant Restaurant, IReadOnlyDictionary<string, int> DishIds) : IDisposable
    {
        public void Dispose() => App.Dispose();
    }

    private static Fixture Create(bool open = true, Dictionary<string, string?>? settings = null)
    {
        var app = new TestApp(settings);
        var restaurant = Restaurant.Onboard("Spice Route", "Pune", TestData.Now);
        restaurant.SetOpen(open);
        app.Store.Seed(restaurant);
        var customer = app.Store.Seed(Customer.SignUp("Asha Verma", Email.Create("asha@example.com"), "9876543210", TestData.Now));

        var dishes = new[]
        {
            app.Store.Seed(TestData.Dish(0, restaurant.Id, "Paneer Tikka", 280m)),
            app.Store.Seed(TestData.Dish(0, restaurant.Id, "Chai", 20m)),
            app.Store.Seed(TestData.Dish(0, restaurant.Id, "Sold Out", 50m, available: false))
        };

        return new Fixture(app, customer, restaurant, dishes.ToDictionary(d => d.Name, d => d.Id));
    }

    private static PlaceOrderRequest Request(Fixture f, params (string dish, int qty)[] items) => new()
    {
        CustomerId = f.Customer.Id,
        RestaurantId = f.Restaurant.Id,
        Items = items.Select(i => new OrderItemRequest { DishId = f.DishIds[i.dish], Quantity = i.qty }).ToList()
    };

    [Fact]
    public async Task Placing_an_order_saves_a_snapshot_with_totals()
    {
        using var f = Create();

        var order = await f.App.Get<PlaceOrderHandler>().HandleAsync(Request(f, ("Paneer Tikka", 1), ("Chai", 2)), default);

        Assert.Equal(OrderStatus.Placed, order.Status);
        Assert.Equal("Spice Route", order.RestaurantName);
        Assert.Equal("Asha Verma", order.CustomerName);
        Assert.Equal(320m, order.Subtotal);
        Assert.Equal(40m, order.DeliveryFee);
        Assert.Equal(360m, order.Total);
        Assert.Collection(order.Items,
            i => Assert.Equal(("Paneer Tikka", 280m, 1, 280m), (i.DishName, i.UnitPrice, i.Quantity, i.LineTotal)),
            i => Assert.Equal(("Chai", 20m, 2, 40m), (i.DishName, i.UnitPrice, i.Quantity, i.LineTotal)));
        Assert.Single(f.App.Store.Orders);
    }

    [Fact]
    public async Task Delivery_fee_follows_configuration()
    {
        using var f = Create(settings: new() { ["Delivery:Fee"] = "99", ["Delivery:FreeDeliveryThreshold"] = "250" });

        var order = await f.App.Get<PlaceOrderHandler>().HandleAsync(Request(f, ("Paneer Tikka", 1)), default); // 280 >= 250

        Assert.Equal(0m, order.DeliveryFee);
        Assert.Equal(280m, order.Total);
    }

    [Fact]
    public async Task Later_menu_edits_do_not_change_a_placed_order()
    {
        using var f = Create();
        var order = await f.App.Get<PlaceOrderHandler>().HandleAsync(Request(f, ("Paneer Tikka", 1)), default);

        await f.App.Get<EditDishHandler>().HandleAsync(f.Restaurant.Id, f.DishIds["Paneer Tikka"],
            new DishRequest { Name = "Renamed", Price = 999m, Category = DishCategory.Starter }, default);

        var reloaded = await f.App.Get<GetOrderHandler>().HandleAsync(order.Id, default);
        Assert.Equal("Paneer Tikka", reloaded.Items.Single().DishName);
        Assert.Equal(280m, reloaded.Items.Single().UnitPrice);
        Assert.Equal(320m, reloaded.Total); // 280 + 40
    }

    [Fact]
    public async Task Rejected_orders_are_never_saved()
    {
        using var f = Create(open: false);
        var place = f.App.Get<PlaceOrderHandler>();

        await Assert.ThrowsAsync<RestaurantClosedException>(() => place.HandleAsync(Request(f, ("Paneer Tikka", 1)), default));
        Assert.Empty(f.App.Store.Orders);

        f.Restaurant.SetOpen(true);
        await Assert.ThrowsAsync<DishesNotOrderableException>(() => place.HandleAsync(Request(f, ("Sold Out", 1)), default));
        Assert.Empty(f.App.Store.Orders);
    }

    [Fact]
    public async Task Unknown_customer_or_restaurant_is_not_found()
    {
        using var f = Create();
        var place = f.App.Get<PlaceOrderHandler>();
        var request = Request(f, ("Chai", 1));

        await Assert.ThrowsAsync<NotFoundException>(() => place.HandleAsync(
            new PlaceOrderRequest { CustomerId = 999, RestaurantId = request.RestaurantId, Items = request.Items }, default));
        await Assert.ThrowsAsync<NotFoundException>(() => place.HandleAsync(
            new PlaceOrderRequest { CustomerId = request.CustomerId, RestaurantId = 999, Items = request.Items }, default));
    }

    [Fact]
    public async Task A_dish_from_another_restaurant_is_named_in_the_error()
    {
        using var f = Create();
        var other = f.App.Store.Seed(Restaurant.Onboard("Other", "Pune", TestData.Now));
        var foreign = f.App.Store.Seed(TestData.Dish(0, other.Id, "Foreign Dish", 10m));

        var request = new PlaceOrderRequest
        {
            CustomerId = f.Customer.Id,
            RestaurantId = f.Restaurant.Id,
            Items = [new OrderItemRequest { DishId = foreign.Id, Quantity = 1 }]
        };

        var ex = await Assert.ThrowsAsync<DishesNotOrderableException>(() => f.App.Get<PlaceOrderHandler>().HandleAsync(request, default));
        Assert.Equal("Foreign Dish", Assert.Single(ex.ProblemDishes).Name);
    }

    [Fact]
    public async Task Order_moves_through_the_lifecycle_and_the_change_time_updates()
    {
        using var f = Create();
        var order = await f.App.Get<PlaceOrderHandler>().HandleAsync(Request(f, ("Chai", 1)), default);
        var advance = f.App.Get<AdvanceOrderStatusHandler>();

        f.App.Clock.Now = TestData.Now.AddMinutes(10);
        var preparing = await advance.HandleAsync(order.Id, OrderStatus.Preparing, default);
        await advance.HandleAsync(order.Id, OrderStatus.OutForDelivery, default);
        var delivered = await advance.HandleAsync(order.Id, OrderStatus.Delivered, default);

        Assert.Equal(OrderStatus.Preparing, preparing.Status);
        Assert.Equal(OrderStatus.Delivered, delivered.Status);
        Assert.Equal(TestData.Now.AddMinutes(10), delivered.StatusChangedAt);
        Assert.Equal(TestData.Now, delivered.PlacedAt);
        await Assert.ThrowsAsync<ConflictException>(() => advance.HandleAsync(order.Id, OrderStatus.Delivered, default));
        await Assert.ThrowsAsync<NotFoundException>(() => advance.HandleAsync(9999, OrderStatus.Preparing, default));
    }

    [Fact]
    public async Task Cancelling_works_only_while_Placed_and_keeps_the_reason()
    {
        using var f = Create();
        var place = f.App.Get<PlaceOrderHandler>();
        var cancel = f.App.Get<CancelOrderHandler>();
        var first = await place.HandleAsync(Request(f, ("Chai", 1)), default);
        var second = await place.HandleAsync(Request(f, ("Chai", 1)), default);
        await f.App.Get<AdvanceOrderStatusHandler>().HandleAsync(second.Id, OrderStatus.Preparing, default);

        var cancelled = await cancel.HandleAsync(first.Id, "  changed my mind ", default);

        Assert.Equal(OrderStatus.Cancelled, cancelled.Status);
        Assert.Equal("changed my mind", cancelled.CancellationReason);
        Assert.Equal(TestData.Now, cancelled.CancelledAt);
        await Assert.ThrowsAsync<ConflictException>(() => cancel.HandleAsync(second.Id, "changed my mind", default));
        await Assert.ThrowsAsync<NotFoundException>(() => cancel.HandleAsync(9999, "changed my mind", default));
    }

    [Fact]
    public async Task History_of_unknown_customer_is_not_found_but_a_customer_without_orders_gets_an_empty_list()
    {
        using var f = Create();
        var history = f.App.Get<GetOrderHistoryHandler>();

        await Assert.ThrowsAsync<NotFoundException>(() => history.HandleAsync(999, new OrderHistoryQuery(), default));
        var empty = await history.HandleAsync(f.Customer.Id, new OrderHistoryQuery(), default);

        Assert.Empty(empty.Items);
        Assert.Equal(0, empty.TotalCount);
    }

    [Fact]
    public async Task History_returns_only_the_customers_own_orders()
    {
        using var f = Create();
        var place = f.App.Get<PlaceOrderHandler>();
        await place.HandleAsync(Request(f, ("Chai", 1)), default);
        var someoneElse = f.App.Store.Seed(Customer.SignUp("Other", Email.Create("o@example.com"), "9000000000", TestData.Now));

        var theirs = await f.App.Get<GetOrderHistoryHandler>().HandleAsync(someoneElse.Id, new OrderHistoryQuery(), default);
        var mine = await f.App.Get<GetOrderHistoryHandler>().HandleAsync(f.Customer.Id, new OrderHistoryQuery(), default);

        Assert.Empty(theirs.Items);
        Assert.Single(mine.Items);
    }
}
