namespace QuickBite.Domain.Common;

/// <summary>Something that happened in the business and that other parts of the system may want to react to.</summary>
public interface IDomainEvent
{
    DateTimeOffset OccurredOn { get; }
}

/// <summary>
/// Non-generic view of an aggregate root, so infrastructure can collect events from every aggregate
/// without knowing its id type.
/// </summary>
public interface IAggregateRoot
{
    IReadOnlyCollection<IDomainEvent> DomainEvents { get; }
    void ClearDomainEvents();
}

/// <summary>
/// The one door into a cluster of objects that must stay consistent together. Repositories exist only for
/// aggregate roots, and the root records <see cref="IDomainEvent"/>s that are published after the transaction commits.
/// </summary>
public abstract class AggregateRoot<TId> : Entity<TId>, IAggregateRoot where TId : notnull, IEquatable<TId>
{
    private readonly List<IDomainEvent> _domainEvents = [];

    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();

    protected void Raise(IDomainEvent domainEvent) => _domainEvents.Add(domainEvent);

    public void ClearDomainEvents() => _domainEvents.Clear();
}
