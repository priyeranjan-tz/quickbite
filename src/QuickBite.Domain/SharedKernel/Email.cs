using QuickBite.Domain.Exceptions;

namespace QuickBite.Domain.SharedKernel;

/// <summary>
/// An email address. It keeps the spelling the customer typed (<see cref="Value"/>) and a lower-cased form
/// (<see cref="Normalized"/>) that is used to decide whether two addresses are the same (US-09 AC2).
/// The shape check is deliberately as lenient as the API's <c>[EmailAddress]</c> attribute: one '@', not at either end.
/// </summary>
public sealed record Email
{
    public const int MaxLength = 254;

    public string Value { get; private init; } = null!;

    private Email() { }

    private Email(string value) => Value = value;

    public string Normalized => Value.ToLowerInvariant();

    public static Email Create(string? value)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
            throw new InvalidValueException("Email is required.");
        if (trimmed.Length > MaxLength)
            throw new InvalidValueException($"Email cannot be longer than {MaxLength} characters.");

        var at = trimmed.IndexOf('@');
        if (at <= 0 || at != trimmed.LastIndexOf('@') || at == trimmed.Length - 1)
            throw new InvalidValueException("Email is not a valid email address.");

        return new Email(trimmed);
    }

    public override string ToString() => Value;
}
