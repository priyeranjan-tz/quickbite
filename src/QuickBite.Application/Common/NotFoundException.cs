using QuickBite.Domain.Exceptions;

namespace QuickBite.Application.Common;

/// <summary>The restaurant, customer, order (or dish) asked for does not exist. HTTP 404.</summary>
/// <remarks>
/// This is a use-case outcome ("the lookup came back empty"), not a business rule, so it lives in Application.
/// It still derives from <see cref="DomainException"/> so the single exception handler treats every expected failure alike.
/// </remarks>
public sealed class NotFoundException(string entity, object key)
    : DomainException($"{entity} with id '{key}' was not found.", "not_found");
