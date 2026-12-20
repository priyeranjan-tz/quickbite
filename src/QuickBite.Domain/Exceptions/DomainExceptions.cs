namespace QuickBite.Domain.Exceptions;

/// <summary>
/// Base type for every error the business can raise on purpose. The single global exception handler
/// in the API maps the concrete subtypes to 404 / 409 / 422; anything else becomes a 500.
/// </summary>
public abstract class DomainException : Exception
{
    protected DomainException(string message) : base(message) { }

    /// <summary>Extra machine-readable details to put on the problem response (may be empty).</summary>
    public virtual IReadOnlyDictionary<string, object?> Extensions { get; } = new Dictionary<string, object?>();
}

/// <summary>The restaurant, customer, order (or dish) asked for does not exist. HTTP 404.</summary>
public sealed class NotFoundException(string entity, object key)
    : DomainException($"{entity} with id '{key}' was not found.");

/// <summary>The request conflicts with the current state: duplicate email, illegal status change. HTTP 409.</summary>
public sealed class ConflictException(string message) : DomainException(message);

/// <summary>The request is well formed but a business rule blocks it. HTTP 422.</summary>
public class BusinessRuleException(string message) : DomainException(message);
