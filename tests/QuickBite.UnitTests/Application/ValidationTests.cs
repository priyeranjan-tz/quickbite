using System.ComponentModel.DataAnnotations;
using QuickBite.Application.Common;
using QuickBite.Application.Customers;
using QuickBite.Application.Menu;
using QuickBite.Application.Orders;
using QuickBite.Application.Restaurants;
using QuickBite.Domain.Menu;
using QuickBite.Domain.Orders;

namespace QuickBite.UnitTests.Application;

/// <summary>
/// The "400 Bad request" rules. [ApiController] runs exactly these attributes before an action executes,
/// so testing them here is testing what the API rejects, without starting a server.
/// </summary>
public class ValidationTests
{
    private static List<ValidationResult> Validate(object model)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);
        return results;
    }

    private static bool IsValid(object model) => Validate(model).Count == 0;

    // ---- Restaurant (US-01)
    [Fact] public void Restaurant_with_name_and_city_is_valid() => Assert.True(IsValid(new CreateRestaurantRequest { Name = "Spice Route", City = "Pune" }));
    [Fact] public void Restaurant_name_of_100_chars_is_valid() => Assert.True(IsValid(new CreateRestaurantRequest { Name = new string('a', 100), City = "Pune" }));
    [Fact] public void Restaurant_name_of_101_chars_is_invalid() => Assert.False(IsValid(new CreateRestaurantRequest { Name = new string('a', 101), City = "Pune" }));
    [Theory, InlineData(""), InlineData("   ")]
    public void Restaurant_name_is_required(string name) => Assert.False(IsValid(new CreateRestaurantRequest { Name = name, City = "Pune" }));
    [Theory, InlineData(""), InlineData("   ")]
    public void Restaurant_city_is_required(string city) => Assert.False(IsValid(new CreateRestaurantRequest { Name = "A", City = city }));

    // ---- Dish (US-05 / US-06)
    private static DishRequest Dish(string name = "Dosa", string? description = null, decimal? price = 100m, DishCategory? category = DishCategory.Starter)
        => new() { Name = name, Description = description, Price = price, Category = category };

    [Fact] public void Valid_dish_passes() => Assert.True(IsValid(Dish()));
    [Fact] public void Description_is_optional() => Assert.True(IsValid(Dish(description: null)));
    [Fact] public void Description_of_500_is_valid() => Assert.True(IsValid(Dish(description: new string('d', 500))));
    [Fact] public void Description_of_501_is_invalid() => Assert.False(IsValid(Dish(description: new string('d', 501))));
    [Fact] public void Dish_name_of_101_is_invalid() => Assert.False(IsValid(Dish(name: new string('n', 101))));
    [Fact] public void Dish_name_is_required() => Assert.False(IsValid(Dish(name: "")));
    [Fact] public void Category_is_required() => Assert.False(IsValid(Dish(category: null)));
    [Fact] public void Undefined_category_number_is_invalid() => Assert.False(IsValid(Dish(category: (DishCategory)99)));

    [Theory]
    [InlineData("0.01", true)]
    [InlineData("10000", true)]
    [InlineData("10000.00", true)]
    [InlineData("0", false)]
    [InlineData("-5", false)]
    [InlineData("10000.01", false)]
    [InlineData("99.999", false)] // more than 2 decimal places
    [InlineData("0.001", false)]
    public void Dish_price_must_be_above_0_and_at_most_10000_with_2_decimals(string price, bool valid)
        => Assert.Equal(valid, IsValid(Dish(price: decimal.Parse(price))));

    [Fact] public void Missing_price_is_invalid_rather_than_zero() => Assert.False(IsValid(Dish(price: null)));

    // ---- Customer (US-09)
    private static SignUpRequest Customer(string name = "Asha Verma", string email = "asha@example.com", string phone = "9876543210")
        => new() { FullName = name, Email = email, Phone = phone };

    [Fact] public void Valid_customer_passes() => Assert.True(IsValid(Customer()));
    [Fact] public void Customer_name_is_required() => Assert.False(IsValid(Customer(name: " ")));
    [Theory, InlineData(""), InlineData("not-an-email"), InlineData("missing-at.example.com"), InlineData("two@@example.com")]
    public void Customer_email_must_be_a_valid_address(string email) => Assert.False(IsValid(Customer(email: email)));
    [Theory, InlineData("987654321"), InlineData("98765432101"), InlineData("98765abcde"), InlineData("98765 4321"), InlineData("+919876543210"), InlineData("")]
    public void Customer_phone_must_be_exactly_10_digits(string phone) => Assert.False(IsValid(Customer(phone: phone)));
    [Fact] public void Phone_with_trailing_newline_is_invalid() => Assert.False(IsValid(Customer(phone: "9876543210\n")));
    [Fact] public void Arabic_indic_digits_are_not_digits_here() => Assert.False(IsValid(Customer(phone: "٩٨٧٦٥٤٣٢١٠")));

    // ---- Order (US-10)
    private static PlaceOrderRequest Order(params (int dish, int qty)[] items) => new()
    {
        CustomerId = 1,
        RestaurantId = 1,
        Items = items.Select(i => new OrderItemRequest { DishId = i.dish, Quantity = i.qty }).ToList()
    };

    [Fact] public void One_dish_order_is_valid() => Assert.True(IsValid(Order((1, 1))));
    [Fact] public void Order_without_dishes_is_invalid() => Assert.False(IsValid(Order()));
    [Fact] public void Twenty_dishes_is_valid() => Assert.True(IsValid(Order(Enumerable.Range(1, 20).Select(i => (i, 1)).ToArray())));
    [Fact] public void Twenty_one_dishes_is_invalid() => Assert.False(IsValid(Order(Enumerable.Range(1, 21).Select(i => (i, 1)).ToArray())));

    [Fact]
    public void The_same_dish_twice_is_invalid_and_the_message_says_to_raise_the_quantity()
    {
        var errors = Validate(Order((5, 1), (6, 1), (5, 2)));
        var error = Assert.Single(errors);
        Assert.Contains("quantity", error.ErrorMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("5", error.ErrorMessage);
    }

    [Theory]
    [InlineData(1, true), InlineData(10, true), InlineData(0, false), InlineData(11, false), InlineData(-1, false)]
    public void Quantity_must_be_1_to_10(int quantity, bool valid)
        => Assert.Equal(valid, IsValid(new OrderItemRequest { DishId = 1, Quantity = quantity }));

    [Fact] public void Missing_quantity_is_invalid() => Assert.False(IsValid(new OrderItemRequest { DishId = 1 }));
    [Fact] public void Missing_dish_id_is_invalid() => Assert.False(IsValid(new OrderItemRequest { Quantity = 1 }));
    [Fact] public void Missing_customer_is_invalid() => Assert.False(IsValid(new PlaceOrderRequest { RestaurantId = 1, Items = [new() { DishId = 1, Quantity = 1 }] }));

    // ---- Cancellation reason (US-16)
    [Theory]
    [InlineData("Changed my mind", true)]
    [InlineData("x", true)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    public void Cancellation_reason_is_required(string reason, bool valid)
        => Assert.Equal(valid, IsValid(new CancelOrderRequest { Reason = reason }));

    [Fact] public void Cancellation_reason_of_250_is_valid() => Assert.True(IsValid(new CancelOrderRequest { Reason = new string('r', 250) }));
    [Fact] public void Cancellation_reason_of_251_is_invalid() => Assert.False(IsValid(new CancelOrderRequest { Reason = new string('r', 251) }));

    // ---- Paging, sorting, filters
    [Theory]
    [InlineData(1, 1, true), InlineData(1, 100, true), InlineData(0, 10, false), InlineData(1, 0, false), InlineData(1, 101, false), InlineData(-3, 10, false)]
    public void Paging_bounds(int page, int pageSize, bool valid)
        => Assert.Equal(valid, IsValid(new RestaurantListQuery { Page = page, PageSize = pageSize }));

    [Fact] public void Unsupported_sort_field_value_is_invalid() => Assert.False(IsValid(new RestaurantListQuery { SortBy = (RestaurantSortField)42 }));
    [Fact] public void Unsupported_dish_sort_field_value_is_invalid() => Assert.False(IsValid(new DishListQuery { SortBy = (DishSortField)42 }));
    [Fact] public void Unsupported_sort_direction_value_is_invalid() => Assert.False(IsValid(new DishListQuery { SortDirection = (SortDirection)9 }));
    [Fact] public void Negative_max_price_is_invalid() => Assert.False(IsValid(new DishListQuery { MaxPrice = -1m }));
    [Fact] public void Unknown_order_status_filter_is_invalid() => Assert.False(IsValid(new OrderHistoryQuery { Status = (OrderStatus)77 }));
    [Fact] public void Status_update_requires_a_status() => Assert.False(IsValid(new UpdateOrderStatusRequest()));
}
