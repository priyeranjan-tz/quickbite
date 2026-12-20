using QuickBite.Domain.Common;

namespace QuickBite.Application.Abstractions;

/// <summary>
/// Commits everything a use case changed as one transaction. Domain events recorded by the aggregates are published
/// only after the commit succeeded, so a handler never reacts to something that was rolled back.
/// Unique-index and concurrent-update failures surface as <c>ConflictException</c>.
/// </summary>
public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

/// <summary>Reacts to one kind of <see cref="IDomainEvent"/>: logging, notifications, other aggregates later on.</summary>
public interface IDomainEventHandler<in TEvent> where TEvent : IDomainEvent
{
    Task HandleAsync(TEvent domainEvent, CancellationToken cancellationToken);
}

/// <summary>Finds and runs the <see cref="IDomainEventHandler{TEvent}"/>s for each event. Implemented in Infrastructure.</summary>
public interface IDomainEventDispatcher
{
    Task DispatchAsync(IEnumerable<IDomainEvent> domainEvents, CancellationToken cancellationToken = default);
}
