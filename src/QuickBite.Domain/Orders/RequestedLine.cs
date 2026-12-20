using QuickBite.Domain.SharedKernel;

namespace QuickBite.Domain.Orders;

/// <summary>A dish and quantity as requested by the customer, before anything has been checked against the menu.</summary>
public readonly record struct RequestedLine(int DishId, Quantity Quantity);
