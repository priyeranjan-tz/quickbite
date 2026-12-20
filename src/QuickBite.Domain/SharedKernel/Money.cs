using QuickBite.Domain.Exceptions;

namespace QuickBite.Domain.SharedKernel;

/// <summary>
/// An amount of Indian rupees, exact to two decimal places. Being a value object it is immutable, compared by value,
/// and can never hold a negative amount or a fraction of a paisa, so no other code needs to re-check that.
/// </summary>
public sealed record Money : IComparable<Money>
{
    public const string Currency = "INR";

    /// <summary>The amount in rupees. Set by the constructor (and by EF Core when loading), never changed afterwards.</summary>
    public decimal Amount { get; private init; }

    private Money() { }

    private Money(decimal amount) => Amount = amount;

    public static Money Zero { get; } = new(0m);

    public static Money Inr(decimal amount)
    {
        if (amount < 0)
            throw new InvalidValueException("Money cannot be negative.");
        if (decimal.Round(amount, 2) != amount)
            throw new InvalidValueException("Money cannot have more than 2 decimal places.");

        // 12.500m and 12.5m are the same amount; store them the same way.
        return new Money(decimal.Round(amount, 2));
    }

    public static Money operator +(Money left, Money right) => new(left.Amount + right.Amount);

    public static Money operator *(Money money, int times) => new(money.Amount * times);

    public static Money operator *(Money money, Quantity quantity) => new(money.Amount * quantity.Value);

    public static bool operator <(Money left, Money right) => left.Amount < right.Amount;
    public static bool operator >(Money left, Money right) => left.Amount > right.Amount;
    public static bool operator <=(Money left, Money right) => left.Amount <= right.Amount;
    public static bool operator >=(Money left, Money right) => left.Amount >= right.Amount;

    public int CompareTo(Money? other) => other is null ? 1 : Amount.CompareTo(other.Amount);

    public override string ToString() => $"{Currency} {Amount:0.00}";
}
