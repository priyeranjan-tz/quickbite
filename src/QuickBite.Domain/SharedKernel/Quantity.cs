using QuickBite.Domain.Exceptions;

namespace QuickBite.Domain.SharedKernel;

/// <summary>How many of one dish a customer orders: 1 to 10 (US-10).</summary>
public sealed record Quantity
{
    public const int Min = 1;
    public const int Max = 10;

    public int Value { get; private init; }

    private Quantity() { }

    private Quantity(int value) => Value = value;

    public static Quantity Of(int value)
    {
        if (value is < Min or > Max)
            throw new InvalidValueException($"Quantity must be between {Min} and {Max}.");

        return new Quantity(value);
    }

    public override string ToString() => Value.ToString();
}
