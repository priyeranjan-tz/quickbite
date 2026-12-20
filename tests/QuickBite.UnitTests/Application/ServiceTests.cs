using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using QuickBite.Application.Common;
using QuickBite.Application.Customers;
using QuickBite.Application.Menu;
using QuickBite.Application.Orders;
using QuickBite.Application.Restaurants;
using QuickBite.Domain.Entities;
using QuickBite.Domain.Enums;
using QuickBite.Domain.Exceptions;
using QuickBite.Infrastructure.Persistence;

namespace QuickBite.UnitTests.Application;

public class RestaurantServiceTests
{
    private static (RestaurantService Service, QuickBiteDbContext Db, FixedTimeProvider Clock) Create()
    {
        var db = TestData.NewDb();
        var clock = new FixedTimeProvider(TestData.Now);
        return (new RestaurantService(db, clock, NullLogger<RestaurantService>.Instance), db, clock);
    }

    [Fact]
    public async Task New_restaurant_starts_closed_and_records_when_it_joined()
    {
        var (service, _, _) = Create();

        var created = await service.CreateAsync(new CreateRestaurantRequest { Name = "  Spice Route ", City = " Pune " }, default);

        Assert.False(created.IsOpen);
        Assert.Equal("Spice Route", created.Name);
        Assert.Equal("Pune", created.City);
        Assert.Equal(TestData.Now, created.JoinedAt);
        Assert.True(created.Id > 0);
    }

    [Fact]
    public async Task Viewing_counts_only_available_dishes()
    {
        var (service, db, _) = Create();
        var restaurant = Restaurant.Onboard("R", "Pune", TestData.Now);
        restaurant.Dishes.Add(TestData.Dish(0, 0, "A"));
        restaurant.Dishes.Add(TestData.Dish(0, 0, "B", available: false));
        restaurant.Dishes.Add(TestData.Dish(0, 0, "C"));
        db.Restaurants.Add(restaurant);
        await db.SaveChangesAsync();

        var view = await service.GetAsync(restaurant.Id, default);

        Assert.Equal(2, view.AvailableDishCount);
    }

    [Fact]
    public async Task Unknown_restaurant_is_not_found()
        => await Assert.ThrowsAsync<NotFoundException>(() => Create().Service.GetAsync(404, default));

    [Fact]
    public async Task List_filters_by_city_case_insensitively_and_by_open_state()
    {
        var (service, db, _) = Create();
        var open = Restaurant.Onboard("Open Pune", "Pune", TestData.Now); open.SetOpen(true);
        db.Restaurants.AddRange(open, Restaurant.Onboard("Closed Pune", "Pune", TestData.Now), Restaurant.Onboard("Delhi One", "Delhi", TestData.Now));
        await db.SaveChangesAsync();

        var inPune = await service.ListAsync(new RestaurantListQuery { City = "pUNE" }, default);
        var openInPune = await service.ListAsync(new RestaurantListQuery { City = "Pune", IsOpen = true }, default);
        var closedAnywhere = await service.ListAsync(new RestaurantListQuery { IsOpen = false }, default);

        Assert.Equal(2, inPune.TotalCount);
        Assert.Equal("Open Pune", Assert.Single(openInPune.Items).Name);
        Assert.Equal(2, closedAnywhere.TotalCount);
    }

    [Fact]
    public async Task List_sorts_by_name_or_join_date_in_either_direction()
    {
        var (service, db, _) = Create();
        db.Restaurants.AddRange(
            Restaurant.Onboard("Bravo", "Pune", TestData.Now.AddDays(-1)),
            Restaurant.Onboard("Alpha", "Pune", TestData.Now.AddDays(-3)),
            Restaurant.Onboard("Charlie", "Pune", TestData.Now.AddDays(-2)));
        await db.SaveChangesAsync();

        async Task<string> Names(RestaurantSortField by, SortDirection dir)
            => string.Join(",", (await service.ListAsync(new RestaurantListQuery { SortBy = by, SortDirection = dir }, default)).Items.Select(r => r.Name));

        Assert.Equal("Alpha,Bravo,Charlie", await Names(RestaurantSortField.Name, SortDirection.Asc));
        Assert.Equal("Charlie,Bravo,Alpha", await Names(RestaurantSortField.Name, SortDirection.Desc));
        Assert.Equal("Alpha,Charlie,Bravo", await Names(RestaurantSortField.JoinedAt, SortDirection.Asc));
        Assert.Equal("Bravo,Charlie,Alpha", await Names(RestaurantSortField.JoinedAt, SortDirection.Desc));
    }

    [Fact]
    public async Task Closing_a_restaurant_does_not_touch_existing_orders()
    {
        var (service, db, _) = Create();
        var restaurant = Restaurant.Onboard("R", "Pune", TestData.Now); restaurant.SetOpen(true);
        var customer = Customer.SignUp("A B", "a@b.co", "9999999999", TestData.Now);
        restaurant.Dishes.Add(TestData.Dish(0, 0, price: 50m));
        db.Restaurants.Add(restaurant); db.Customers.Add(customer);
        await db.SaveChangesAsync();
        var order = Order.Place(customer.Id, restaurant, [new(restaurant.Dishes.First().Id, 1)], restaurant.Dishes.ToList(), TestData.DefaultFee, TestData.Now);
        db.Orders.Add(order);
        await db.SaveChangesAsync();

        await service.SetOpenStatusAsync(restaurant.Id, false, default);

        Assert.Equal(OrderStatus.Placed, db.Orders.Single().Status);
        Assert.False((await service.GetAsync(restaurant.Id, default)).IsOpen);
    }
}

public class MenuServiceTests
{
    private static (MenuService Service, QuickBiteDbContext Db, int RestaurantId) Create()
    {
        var db = TestData.NewDb();
        var restaurant = Restaurant.Onboard("R", "Pune", TestData.Now);
        db.Restaurants.Add(restaurant);
        db.SaveChanges();
        return (new MenuService(db, NullLogger<MenuService>.Instance), db, restaurant.Id);
    }

    private static DishRequest Req(string name = "Dosa", decimal price = 100m, DishCategory category = DishCategory.MainCourse)
        => new() { Name = name, Price = price, Category = category };

    [Fact]
    public async Task New_dish_is_available_by_default()
    {
        var (service, _, restaurantId) = Create();

        var dish = await service.AddDishAsync(restaurantId, Req(), default);

        Assert.True(dish.IsAvailable);
        Assert.Equal(restaurantId, dish.RestaurantId);
    }

    [Fact]
    public async Task Adding_to_an_unknown_restaurant_is_not_found()
        => await Assert.ThrowsAsync<NotFoundException>(() => Create().Service.AddDishAsync(999, Req(), default));

    [Fact]
    public async Task Listing_an_unknown_restaurants_menu_is_not_found()
        => await Assert.ThrowsAsync<NotFoundException>(() => Create().Service.ListAsync(999, new DishListQuery(), default));

    [Fact]
    public async Task Editing_a_dish_changes_its_fields()
    {
        var (service, _, restaurantId) = Create();
        var dish = await service.AddDishAsync(restaurantId, Req("Old", 100m, DishCategory.Starter), default);

        var edited = await service.UpdateDishAsync(restaurantId, dish.Id, Req("New", 150.50m, DishCategory.Dessert), default);

        Assert.Equal("New", edited.Name);
        Assert.Equal(150.50m, edited.Price);
        Assert.Equal(DishCategory.Dessert, edited.Category);
    }

    [Fact]
    public async Task A_dish_cannot_be_edited_through_another_restaurant()
    {
        var (service, db, restaurantId) = Create();
        var other = Restaurant.Onboard("Other", "Pune", TestData.Now);
        db.Restaurants.Add(other);
        await db.SaveChangesAsync();
        var dish = await service.AddDishAsync(restaurantId, Req(), default);

        await Assert.ThrowsAsync<NotFoundException>(() => service.UpdateDishAsync(other.Id, dish.Id, Req("Hijack"), default));
    }

    [Fact]
    public async Task Dishes_can_be_switched_off_and_on_and_are_never_deleted()
    {
        var (service, db, restaurantId) = Create();
        var dish = await service.AddDishAsync(restaurantId, Req(), default);

        var off = await service.SetAvailabilityAsync(restaurantId, dish.Id, false, default);
        var on = await service.SetAvailabilityAsync(restaurantId, dish.Id, true, default);

        Assert.False(off.IsAvailable);
        Assert.True(on.IsAvailable);
        Assert.Equal(1, db.Dishes.Count());
    }

    [Fact]
    public async Task Menu_filters_by_category_max_price_and_availability()
    {
        var (service, _, restaurantId) = Create();
        await service.AddDishAsync(restaurantId, Req("Soup", 90m, DishCategory.Starter), default);
        await service.AddDishAsync(restaurantId, Req("Curry", 300m, DishCategory.MainCourse), default);
        var cake = await service.AddDishAsync(restaurantId, Req("Cake", 120m, DishCategory.Dessert), default);
        await service.SetAvailabilityAsync(restaurantId, cake.Id, false, default);

        var starters = await service.ListAsync(restaurantId, new DishListQuery { Category = DishCategory.Starter }, default);
        var cheap = await service.ListAsync(restaurantId, new DishListQuery { MaxPrice = 120m }, default);
        var available = await service.ListAsync(restaurantId, new DishListQuery { AvailableOnly = true }, default);
        var combined = await service.ListAsync(restaurantId, new DishListQuery { MaxPrice = 120m, AvailableOnly = true }, default);

        Assert.Equal("Soup", Assert.Single(starters.Items).Name);
        Assert.Equal(2, cheap.TotalCount);       // 120 is "at most 120"
        Assert.Equal(2, available.TotalCount);
        Assert.Equal("Soup", Assert.Single(combined.Items).Name);
    }

    [Fact]
    public async Task Menu_can_be_filtered_to_vegetarian_dishes_and_shows_the_flag()
    {
        var (service, _, restaurantId) = Create();
        await service.AddDishAsync(restaurantId, new DishRequest { Name = "Dal", Price = 100m, Category = DishCategory.MainCourse, IsVegetarian = true }, default);
        await service.AddDishAsync(restaurantId, new DishRequest { Name = "Kebab", Price = 100m, Category = DishCategory.Starter }, default);

        var all = await service.ListAsync(restaurantId, new DishListQuery { SortBy = DishSortField.Name }, default);
        var vegOnly = await service.ListAsync(restaurantId, new DishListQuery { VegetarianOnly = true }, default);

        Assert.Equal(new[] { ("Dal", true), ("Kebab", false) }, all.Items.Select(d => (d.Name, d.IsVegetarian)));
        Assert.Equal("Dal", Assert.Single(vegOnly.Items).Name);
    }

    [Fact]
    public async Task Menu_sorts_by_price_or_name()
    {
        var (service, _, restaurantId) = Create();
        await service.AddDishAsync(restaurantId, Req("B", 30m), default);
        await service.AddDishAsync(restaurantId, Req("C", 10m), default);
        await service.AddDishAsync(restaurantId, Req("A", 20m), default);

        async Task<string> Names(DishSortField by, SortDirection dir)
            => string.Join("", (await service.ListAsync(restaurantId, new DishListQuery { SortBy = by, SortDirection = dir }, default)).Items.Select(d => d.Name));

        Assert.Equal("ABC", await Names(DishSortField.Name, SortDirection.Asc));
        Assert.Equal("CBA", await Names(DishSortField.Name, SortDirection.Desc));
        Assert.Equal("CAB", await Names(DishSortField.Price, SortDirection.Asc));
        Assert.Equal("BAC", await Names(DishSortField.Price, SortDirection.Desc));
    }
}

public class CustomerServiceTests
{
    private static (CustomerService Service, QuickBiteDbContext Db) Create()
    {
        var db = TestData.NewDb();
        return (new CustomerService(db, new FixedTimeProvider(TestData.Now), NullLogger<CustomerService>.Instance), db);
    }

    private static SignUpRequest Req(string email = "asha@example.com") => new() { FullName = "Asha Verma", Email = email, Phone = "9876543210" };

    [Fact]
    public async Task Sign_up_records_when_the_customer_joined()
    {
        var created = await Create().Service.SignUpAsync(Req(), default);

        Assert.Equal(TestData.Now, created.JoinedAt);
        Assert.Equal("asha@example.com", created.Email);
    }

    [Theory]
    [InlineData("asha@example.com")]
    [InlineData("ASHA@EXAMPLE.COM")]
    [InlineData("Asha@Example.Com")]
    [InlineData("  asha@example.com  ")]
    public async Task Registering_the_same_email_in_any_case_is_a_conflict(string again)
    {
        var (service, _) = Create();
        await service.SignUpAsync(Req("asha@example.com"), default);

        var ex = await Assert.ThrowsAsync<ConflictException>(() => service.SignUpAsync(Req(again), default));

        Assert.Equal("duplicate_email", ex.Code);
    }

    [Fact]
    public async Task Different_emails_can_both_register()
    {
        var (service, db) = Create();
        await service.SignUpAsync(Req("a@example.com"), default);
        await service.SignUpAsync(Req("b@example.com"), default);

        Assert.Equal(2, db.Customers.Count());
    }
}

public class OrderServiceTests
{
    private sealed record Fixture(OrderService Service, QuickBiteDbContext Db, FixedTimeProvider Clock, Customer Customer, Restaurant Restaurant);

    private static Fixture Create(bool open = true, DeliveryFeeOptions? fee = null)
    {
        var db = TestData.NewDb();
        var clock = new FixedTimeProvider(TestData.Now);
        var restaurant = Restaurant.Onboard("Spice Route", "Pune", TestData.Now);
        restaurant.SetOpen(open);
        restaurant.Dishes.Add(TestData.Dish(0, 0, "Paneer Tikka", 280m));
        restaurant.Dishes.Add(TestData.Dish(0, 0, "Chai", 20m));
        restaurant.Dishes.Add(TestData.Dish(0, 0, "Sold Out", 50m, available: false));
        var customer = Customer.SignUp("Asha Verma", "asha@example.com", "9876543210", TestData.Now);
        db.Restaurants.Add(restaurant);
        db.Customers.Add(customer);
        db.SaveChanges();
        var service = new OrderService(db, Options.Create(fee ?? new DeliveryFeeOptions()), clock, NullLogger<OrderService>.Instance);
        return new Fixture(service, db, clock, customer, restaurant);
    }

    private static PlaceOrderRequest Request(Fixture f, params (string dish, int qty)[] items) => new()
    {
        CustomerId = f.Customer.Id,
        RestaurantId = f.Restaurant.Id,
        Items = items.Select(i => new OrderItemRequest { DishId = f.Restaurant.Dishes.Single(d => d.Name == i.dish).Id, Quantity = i.qty }).ToList()
    };

    [Fact]
    public async Task Placing_an_order_saves_a_snapshot_with_totals()
    {
        var f = Create();

        var order = await f.Service.PlaceAsync(Request(f, ("Paneer Tikka", 1), ("Chai", 2)), default);

        Assert.Equal(OrderStatus.Placed, order.Status);
        Assert.Equal("Spice Route", order.RestaurantName);
        Assert.Equal("Asha Verma", order.CustomerName);
        Assert.Equal(320m, order.Subtotal);
        Assert.Equal(40m, order.DeliveryFee);
        Assert.Equal(360m, order.Total);
        Assert.Collection(order.Items,
            i => Assert.Equal(("Paneer Tikka", 280m, 1, 280m), (i.DishName, i.UnitPrice, i.Quantity, i.LineTotal)),
            i => Assert.Equal(("Chai", 20m, 2, 40m), (i.DishName, i.UnitPrice, i.Quantity, i.LineTotal)));
    }

    [Fact]
    public async Task Delivery_fee_follows_configuration()
    {
        var f = Create(fee: new DeliveryFeeOptions { Fee = 99m, FreeDeliveryThreshold = 250m });

        var order = await f.Service.PlaceAsync(Request(f, ("Paneer Tikka", 1)), default); // 280 >= 250

        Assert.Equal(0m, order.DeliveryFee);
        Assert.Equal(280m, order.Total);
    }

    [Fact]
    public async Task Later_menu_edits_do_not_change_a_placed_order()
    {
        var f = Create();
        var order = await f.Service.PlaceAsync(Request(f, ("Paneer Tikka", 1)), default);

        var dish = f.Db.Dishes.Single(d => d.Name == "Paneer Tikka");
        dish.Update("Renamed", null, 999m, DishCategory.Starter);
        await f.Db.SaveChangesAsync();

        var reloaded = await f.Service.GetAsync(order.Id, default);
        Assert.Equal("Paneer Tikka", reloaded.Items.Single().DishName);
        Assert.Equal(280m, reloaded.Items.Single().UnitPrice);
        Assert.Equal(320m, reloaded.Total); // 280 + 40
    }

    [Fact]
    public async Task Rejected_orders_are_never_saved()
    {
        var f = Create(open: false);

        await Assert.ThrowsAsync<RestaurantClosedException>(() => f.Service.PlaceAsync(Request(f, ("Paneer Tikka", 1)), default));
        Assert.Empty(f.Db.Orders);

        f.Restaurant.SetOpen(true);
        await f.Db.SaveChangesAsync();
        await Assert.ThrowsAsync<DishesNotOrderableException>(() => f.Service.PlaceAsync(Request(f, ("Sold Out", 1)), default));
        Assert.Empty(f.Db.Orders);
    }

    [Fact]
    public async Task Unknown_customer_or_restaurant_is_not_found()
    {
        var f = Create();
        var request = Request(f, ("Chai", 1));

        await Assert.ThrowsAsync<NotFoundException>(() => f.Service.PlaceAsync(
            new PlaceOrderRequest { CustomerId = 999, RestaurantId = request.RestaurantId, Items = request.Items }, default));
        await Assert.ThrowsAsync<NotFoundException>(() => f.Service.PlaceAsync(
            new PlaceOrderRequest { CustomerId = request.CustomerId, RestaurantId = 999, Items = request.Items }, default));
    }

    [Fact]
    public async Task A_dish_from_another_restaurant_is_named_in_the_error()
    {
        var f = Create();
        var other = Restaurant.Onboard("Other", "Pune", TestData.Now);
        other.Dishes.Add(TestData.Dish(0, 0, "Foreign Dish", 10m));
        f.Db.Restaurants.Add(other);
        await f.Db.SaveChangesAsync();

        var request = new PlaceOrderRequest
        {
            CustomerId = f.Customer.Id,
            RestaurantId = f.Restaurant.Id,
            Items = [new OrderItemRequest { DishId = other.Dishes.Single().Id, Quantity = 1 }]
        };

        var ex = await Assert.ThrowsAsync<DishesNotOrderableException>(() => f.Service.PlaceAsync(request, default));
        Assert.Equal("Foreign Dish", Assert.Single(ex.ProblemDishes).Name);
    }

    [Fact]
    public async Task Order_moves_through_the_lifecycle_and_the_change_time_updates()
    {
        var f = Create();
        var order = await f.Service.PlaceAsync(Request(f, ("Chai", 1)), default);

        f.Clock.Now = TestData.Now.AddMinutes(10);
        var preparing = await f.Service.AdvanceAsync(order.Id, OrderStatus.Preparing, default);
        await f.Service.AdvanceAsync(order.Id, OrderStatus.OutForDelivery, default);
        var delivered = await f.Service.AdvanceAsync(order.Id, OrderStatus.Delivered, default);

        Assert.Equal(OrderStatus.Preparing, preparing.Status);
        Assert.Equal(OrderStatus.Delivered, delivered.Status);
        Assert.Equal(TestData.Now.AddMinutes(10), delivered.StatusChangedAt);
        Assert.Equal(TestData.Now, delivered.PlacedAt);
        await Assert.ThrowsAsync<ConflictException>(() => f.Service.AdvanceAsync(order.Id, OrderStatus.Delivered, default));
    }

    [Fact]
    public async Task Cancelling_works_only_while_Placed()
    {
        var f = Create();
        var first = await f.Service.PlaceAsync(Request(f, ("Chai", 1)), default);
        var second = await f.Service.PlaceAsync(Request(f, ("Chai", 1)), default);
        await f.Service.AdvanceAsync(second.Id, OrderStatus.Preparing, default);

        var cancelled = await f.Service.CancelAsync(first.Id, "changed my mind", default);

        Assert.Equal(OrderStatus.Cancelled, cancelled.Status);
        await Assert.ThrowsAsync<ConflictException>(() => f.Service.CancelAsync(second.Id, "changed my mind", default));
        await Assert.ThrowsAsync<NotFoundException>(() => f.Service.CancelAsync(9999, "changed my mind", default));
    }

    [Fact]
    public async Task History_is_newest_first_filterable_and_paged()
    {
        var f = Create();
        for (var i = 0; i < 5; i++)
        {
            f.Clock.Now = TestData.Now.AddHours(i);
            await f.Service.PlaceAsync(Request(f, ("Chai", 1), ("Paneer Tikka", 1)), default);
        }
        await f.Service.CancelAsync(2, "changed my mind", default);

        var all = await f.Service.GetHistoryAsync(f.Customer.Id, new OrderHistoryQuery { PageSize = 3 }, default);
        var cancelled = await f.Service.GetHistoryAsync(f.Customer.Id, new OrderHistoryQuery { Status = OrderStatus.Cancelled }, default);

        Assert.Equal(5, all.TotalCount);
        Assert.Equal(2, all.TotalPages);
        Assert.Equal(new[] { 5, 4, 3 }, all.Items.Select(o => o.Id));
        Assert.All(all.Items, o => { Assert.Equal(2, o.DishCount); Assert.Equal("Spice Route", o.RestaurantName); });
        Assert.Equal(2, Assert.Single(cancelled.Items).Id);
    }

    [Fact]
    public async Task History_of_unknown_customer_is_not_found_but_a_customer_without_orders_gets_an_empty_list()
    {
        var f = Create();

        await Assert.ThrowsAsync<NotFoundException>(() => f.Service.GetHistoryAsync(999, new OrderHistoryQuery(), default));
        var empty = await f.Service.GetHistoryAsync(f.Customer.Id, new OrderHistoryQuery(), default);

        Assert.Empty(empty.Items);
        Assert.Equal(0, empty.TotalCount);
    }
}
