using QuickBite.Domain.Exceptions;
using QuickBite.Domain.SharedKernel;

namespace QuickBite.UnitTests.Domain;

public class MoneyTests
{
    [Theory]
    [InlineData("0")]
    [InlineData("0.01")]
    [InlineData("499.99")]
    [InlineData("10000.00")]
    public void Valid_amounts_are_kept_exactly(string amount)
        => Assert.Equal(decimal.Parse(amount), Money.Inr(decimal.Parse(amount)).Amount);

    [Theory]
    [InlineData("-0.01")]
    [InlineData("-100")]
    public void Negative_money_is_refused(string amount)
        => Assert.Throws<InvalidValueException>(() => Money.Inr(decimal.Parse(amount)));

    [Theory]
    [InlineData("10.999")]
    [InlineData("0.001")]
    [InlineData("99.995")]
    public void A_fraction_of_a_paisa_is_refused_not_rounded(string amount)
        => Assert.Throws<InvalidValueException>(() => Money.Inr(decimal.Parse(amount)));

    [Fact]
    public void Extra_trailing_zeros_are_the_same_amount()
    {
        Assert.Equal(Money.Inr(12.5m), Money.Inr(12.500m));
        Assert.Equal(2, decimal.GetBits(Money.Inr(12.500m).Amount)[3] >> 16 & 0xFF); // stored with exactly 2 decimals
    }

    [Fact]
    public void Money_is_compared_by_value_not_by_reference()
    {
        Assert.Equal(Money.Inr(50m), Money.Inr(50m));
        Assert.NotEqual(Money.Inr(50m), Money.Inr(50.01m));
        Assert.Equal(Money.Inr(50m).GetHashCode(), Money.Inr(50m).GetHashCode());
    }

    [Fact]
    public void Money_adds_and_multiplies_exactly_with_no_floating_point_drift()
    {
        // 0.1 + 0.2 is the classic double failure; decimal money must give exactly 0.30.
        Assert.Equal(0.30m, (Money.Inr(0.1m) + Money.Inr(0.2m)).Amount);
        Assert.Equal(299.97m, (Money.Inr(99.99m) * 3).Amount);
        Assert.Equal(299.97m, (Money.Inr(99.99m) * Quantity.Of(3)).Amount);
        Assert.Equal(Money.Zero, Money.Inr(0m));
    }

    [Fact]
    public void Money_compares_in_order()
    {
        Assert.True(Money.Inr(499.99m) < Money.Inr(500m));
        Assert.True(Money.Inr(500m) >= Money.Inr(500m));
        Assert.True(Money.Inr(500.01m) > Money.Inr(500m));
        Assert.True(Money.Inr(1m) <= Money.Inr(1m));
    }

    [Fact]
    public void Money_prints_with_its_currency()
        => Assert.Equal("INR 40.00", Money.Inr(40m).ToString());
}

public class QuantityTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(10)]
    public void One_to_ten_is_allowed(int value)
        => Assert.Equal(value, Quantity.Of(value).Value);

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(11)]
    [InlineData(int.MaxValue)]
    public void Anything_else_is_refused(int value)
        => Assert.Throws<InvalidValueException>(() => Quantity.Of(value));

    [Fact]
    public void Quantities_are_compared_by_value()
        => Assert.Equal(Quantity.Of(3), Quantity.Of(3));
}

public class EmailTests
{
    [Theory]
    [InlineData("asha@example.com")]
    [InlineData("a@b")]
    [InlineData("first.last+tag@sub.example.co.in")]
    public void Ordinary_addresses_are_accepted(string text)
        => Assert.Equal(text, Email.Create(text).Value);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("no-at-sign")]
    [InlineData("@leading.com")]
    [InlineData("trailing@")]
    [InlineData("two@@signs.com")]
    [InlineData("a@b@c.com")]
    public void Malformed_addresses_are_refused(string? text)
        => Assert.Throws<InvalidValueException>(() => Email.Create(text));

    [Fact]
    public void An_address_longer_than_254_characters_is_refused()
    {
        var tooLong = new string('a', 250) + "@x.co"; // 255 characters
        Assert.Throws<InvalidValueException>(() => Email.Create(tooLong));
        Assert.Equal(254, Email.Create(tooLong[1..]).Value.Length);
    }

    [Fact]
    public void Surrounding_spaces_are_trimmed_but_the_customers_capitalisation_is_kept()
    {
        var email = Email.Create("  Asha@Example.Com ");

        Assert.Equal("Asha@Example.Com", email.Value);
        Assert.Equal("asha@example.com", email.Normalized);
    }

    [Fact]
    public void Two_spellings_of_one_address_have_the_same_normalized_form_but_are_different_values()
    {
        var typedTwice = (Upper: Email.Create("ASHA@EXAMPLE.COM"), Lower: Email.Create("asha@example.com"));

        Assert.Equal(typedTwice.Upper.Normalized, typedTwice.Lower.Normalized);
        Assert.NotEqual(typedTwice.Upper, typedTwice.Lower);
    }
}
