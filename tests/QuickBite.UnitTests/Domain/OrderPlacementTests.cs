using QuickBite.Domain.Exceptions;
using QuickBite.Domain.Menu;
using QuickBite.Domain.Orders;
using QuickBite.Domain.Restaurants;
using QuickBite.Domain.SharedKernel;

namespace QuickBite.UnitTests.Domain;

public class OrderPlacementTests
{
    private static Order Place(Restaurant restaurant, RequestedLine[] lines, params Dish[] dishes)
        => Order.Place(customerId: 7, restaurant, lines, dishes, TestData.DefaultFee, TestData.Now);

    [Fact]
    public void New_order_is_Placed_and_records_when()
    {
        var restaurant = TestData.OpenRestaurant();
        var order = Place(restaurant, [TestData.Line(1, 1)], TestData.Dish(1, restaurant.Id));

        Assert.Equal(OrderStatus.Placed, order.Status);
        Assert.Equal(TestData.Now, order.PlacedAt);
        Assert.Equal(TestData.Now, order.StatusChangedAt);
        Assert.Equal(7, order.CustomerId);
        Assert.Equal(restaurant.Id, order.RestaurantId);
    }

    [Theory]
    [InlineData("320.00", "40.00", "360.00")]
    [InlineData("499.99", "40.00", "539.99")]
    [InlineData("500.00", "0.00", "500.00")]
    public void Totals_match_the_assignment_examples(string dishPrice, string fee, string total)
    {
        var restaurant = TestData.OpenRestaurant();
        var order = Place(restaurant, [TestData.Line(1, 1)], TestData.Dish(1, restaurant.Id, price: decimal.Parse(dishPrice)));

        Assert.Equal(decimal.Parse(dishPrice), order.Subtotal.Amount);
        Assert.Equal(decimal.Parse(fee), order.DeliveryFee.Amount);
        Assert.Equal(decimal.Parse(total), order.Total.Amount);
    }

    [Fact]
    public void Lines_are_price_times_quantity_and_subtotal_is_their_sum()
    {
        var restaurant = TestData.OpenRestaurant();
        var order = Place(restaurant, [TestData.Line(1, 3), TestData.Line(2, 2)],
            TestData.Dish(1, restaurant.Id, "Dosa", 99.99m),
            TestData.Dish(2, restaurant.Id, "Chai", 20.50m));

        var lines = order.Items.ToList();
        Assert.Equal(299.97m, lines[0].LineTotal.Amount);
        Assert.Equal(41.00m, lines[1].LineTotal.Amount);
        Assert.Equal(340.97m, order.Subtotal.Amount);
        Assert.Equal(40m, order.DeliveryFee.Amount);
        Assert.Equal(380.97m, order.Total.Amount);
    }

    [Fact]
    public void Order_keeps_the_dish_name_and_price_from_the_moment_of_ordering()
    {
        var restaurant = TestData.OpenRestaurant();
        var dish = TestData.Dish(1, restaurant.Id, "Paneer Tikka", 280m);
        var order = Place(restaurant, [TestData.Line(1, 2)], dish);

        // The restaurant later renames the dish and doubles the price.
        dish.Update("Paneer Tikka Deluxe", "now with truffle", Money.Inr(560m), DishCategory.Starter);

        var line = Assert.Single(order.Items);
        Assert.Equal("Paneer Tikka", line.DishName);
        Assert.Equal(280m, line.UnitPrice.Amount);
        Assert.Equal(560m, line.LineTotal.Amount);
        Assert.Equal(560m, order.Subtotal.Amount);
    }

    [Fact]
    public void Dish_vegetarian_flag_defaults_to_false_and_is_kept_when_an_edit_does_not_mention_it()
    {
        var plain = Dish.Create(1, "Kebab", null, Money.Inr(100m), DishCategory.Starter);
        var veg = Dish.Create(1, "Dal", null, Money.Inr(100m), DishCategory.MainCourse, isVegetarian: true);

        veg.Update("Dal Tadka", null, Money.Inr(110m), DishCategory.MainCourse);                   // flag not mentioned
        plain.Update("Kebab", null, Money.Inr(100m), DishCategory.Starter, isVegetarian: false);   // explicit

        Assert.False(plain.IsVegetarian);
        Assert.True(veg.IsVegetarian);

        veg.Update("Dal Tadka", null, Money.Inr(110m), DishCategory.MainCourse, isVegetarian: false);
        Assert.False(veg.IsVegetarian);
    }

    [Fact]
    public void Closed_restaurant_rejects_the_order()
    {
        var restaurant = TestData.ClosedRestaurant();
        var ex = Assert.Throws<RestaurantClosedException>(
            () => Place(restaurant, [TestData.Line(1, 1)], TestData.Dish(1, restaurant.Id)));

        Assert.Contains("closed", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Closed_restaurant_is_reported_before_dish_problems()
    {
        var restaurant = TestData.ClosedRestaurant();
        Assert.Throws<RestaurantClosedException>(
            () => Place(restaurant, [TestData.Line(99, 1)] /* dish does not even exist */));
    }

    [Fact]
    public void Problem_dishes_are_all_named_with_their_reason()
    {
        var restaurant = TestData.OpenRestaurant(id: 1);
        var ok = TestData.Dish(1, 1, "Fine Dish");
        var soldOut = TestData.Dish(2, 1, "Sold Out", available: false);
        var elsewhere = TestData.Dish(3, restaurantId: 2, "Other Place Dish");

        var ex = Assert.Throws<DishesNotOrderableException>(() =>
            Place(restaurant, [TestData.Line(1, 1), TestData.Line(2, 1), TestData.Line(3, 1), TestData.Line(4, 1)], ok, soldOut, elsewhere));

        Assert.Collection(ex.ProblemDishes,
            p => Assert.Equal(new ProblemDish(2, "Sold Out", ProblemDishReasons.Unavailable), p),
            p => Assert.Equal(new ProblemDish(3, "Other Place Dish", ProblemDishReasons.BelongsToAnotherRestaurant), p),
            p => Assert.Equal(new ProblemDish(4, null, ProblemDishReasons.NotFound), p));
        Assert.Contains("Sold Out", ex.Message);
        Assert.Contains("Other Place Dish", ex.Message);
    }

    [Fact]
    public void Dish_with_wrong_restaurant_is_reported_even_if_it_is_also_unavailable()
    {
        var restaurant = TestData.OpenRestaurant(id: 1);
        var dish = TestData.Dish(5, restaurantId: 2, available: false);

        var ex = Assert.Throws<DishesNotOrderableException>(() => Place(restaurant, [TestData.Line(5, 1)], dish));

        Assert.Equal(ProblemDishReasons.BelongsToAnotherRestaurant, Assert.Single(ex.ProblemDishes).Reason);
    }
}
