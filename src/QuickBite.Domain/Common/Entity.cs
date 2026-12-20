namespace QuickBite.Domain.Common;

/// <summary>
/// Something with an identity that outlives its attribute values. Two entities are the same entity when they have
/// the same type and the same id (not when their fields happen to match, which is how value objects behave).
/// </summary>
public abstract class Entity<TId> where TId : notnull, IEquatable<TId>
{
    /// <summary>Assigned by the database on first save; only the persistence layer ever sets it.</summary>
    public TId Id { get; protected set; } = default!;

    private bool IsTransient => EqualityComparer<TId>.Default.Equals(Id, default!);

    public override bool Equals(object? obj)
    {
        if (obj is not Entity<TId> other || other.GetType() != GetType()) return false;
        if (ReferenceEquals(this, other)) return true;

        // Entities that have not been saved yet have no identity to compare, so only the same instance is equal.
        return !IsTransient && !other.IsTransient && Id.Equals(other.Id);
    }

    public override int GetHashCode() => IsTransient ? base.GetHashCode() : HashCode.Combine(GetType(), Id);

    public static bool operator ==(Entity<TId>? left, Entity<TId>? right) => left?.Equals(right) ?? right is null;
    public static bool operator !=(Entity<TId>? left, Entity<TId>? right) => !(left == right);
}
