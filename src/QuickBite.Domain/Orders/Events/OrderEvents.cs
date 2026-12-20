using QuickBite.Domain.Common;

namespace QuickBite.Domain.Orders.Events;

// Events are named in the past tense: they are facts. They carry the aggregate itself, not copies of its fields,
// because the database only assigns the order id when the transaction commits, and events are published after that.

/// <summary>A customer's order was accepted (US-10).</summary>
public sealed record OrderPlaced(Order Order, DateTimeOffset OccurredOn) : IDomainEvent;

/// <summary>An order moved from one status to another, including to Cancelled (US-13, US-14).</summary>
public sealed record OrderStatusChanged(Order Order, OrderStatus Previous, OrderStatus Current, DateTimeOffset OccurredOn)
    : IDomainEvent;

/// <summary>The customer cancelled an order and said why (US-14, US-16).</summary>
public sealed record OrderCancelled(Order Order, string Reason, DateTimeOffset OccurredOn) : IDomainEvent;
