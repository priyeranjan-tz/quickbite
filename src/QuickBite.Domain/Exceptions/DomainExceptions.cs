namespace QuickBite.Domain.Exceptions;

/// <summary>
/// Base type for every error the business can raise on purpose. The single global exception handler
/// in the API maps the concrete subtypes to 404 / 409 / 422; anything else becomes a 500.
/// </summary>
public abstract class DomainException : Exception
{
    protected DomainException(string message, string code) : base(message) => Code = code;

    /// <summary>Stable, machine-readable identifier clients can switch on (the message is for humans).</summary>
    public string Code { get; }

    /// <summary>Extra machine-readable details to put on the problem response (may be empty).</summary>
    public virtual IReadOnlyDictionary<string, object?> Extensions { get; } = new Dictionary<string, object?>();
}

/// <summary>The request conflicts with the current state: duplicate email, illegal status change. HTTP 409.</summary>
public sealed class ConflictException(string message, string code = "conflict") : DomainException(message, code);

/// <summary>The request is well formed but a business rule blocks it. HTTP 422.</summary>
public class BusinessRuleException(string message, string code = "business_rule_violated") : DomainException(message, code);

/// <summary>
/// A value object or aggregate refused a value it can never hold (negative money, quantity 11, a malformed email).
/// The API validates requests first and answers 400, so reaching this means a caller skipped that check: HTTP 422.
/// </summary>
public sealed class InvalidValueException(string message) : BusinessRuleException(message, "invalid_value");

/// <summary>US-10 AC5: the restaurant is closed, so it cannot take new orders.</summary>
public sealed class RestaurantClosedException(int restaurantId, string restaurantName)
    : BusinessRuleException($"Restaurant '{restaurantName}' is closed and cannot take new orders right now.", "restaurant_closed")
{
    public override IReadOnlyDictionary<string, object?> Extensions { get; } =
        new Dictionary<string, object?> { ["restaurantId"] = restaurantId };
}

public static class ProblemDishReasons
{
    public const string NotFound = "NotFound";
    public const string BelongsToAnotherRestaurant = "BelongsToAnotherRestaurant";
    public const string Unavailable = "Unavailable";
}

/// <param name="DishId">The id the customer sent.</param>
/// <param name="Name">The dish name when the dish exists, otherwise null.</param>
/// <param name="Reason">One of <see cref="ProblemDishReasons"/>.</param>
public sealed record ProblemDish(int DishId, string? Name, string Reason);

/// <summary>US-10 AC6: one or more dishes belong to another restaurant or are unavailable. The response names them.</summary>
public sealed class DishesNotOrderableException : BusinessRuleException
{
    public DishesNotOrderableException(IReadOnlyList<ProblemDish> problemDishes)
        : base("Some dishes cannot be ordered: " + string.Join("; ", problemDishes.Select(Describe)) + ".", "dishes_not_orderable")
    {
        ProblemDishes = problemDishes;
        Extensions = new Dictionary<string, object?> { ["problemDishes"] = problemDishes };
    }

    public IReadOnlyList<ProblemDish> ProblemDishes { get; }
    public override IReadOnlyDictionary<string, object?> Extensions { get; }

    private static string Describe(ProblemDish d) => d.Reason switch
    {
        ProblemDishReasons.Unavailable => $"'{d.Name}' (id {d.DishId}) is currently unavailable",
        ProblemDishReasons.BelongsToAnotherRestaurant => $"'{d.Name}' (id {d.DishId}) belongs to a different restaurant",
        _ => $"dish {d.DishId} does not exist"
    };
}
