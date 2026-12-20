using QuickBite.Domain.Common;
using QuickBite.Domain.SharedKernel;

namespace QuickBite.Domain.Customers;

public class Customer : AggregateRoot<int>
{
    public const int FullNameMaxLength = 100;
    public const int PhoneLength = 10;

    public string FullName { get; private set; } = null!;
    public Email Email { get; private set; } = null!;

    /// <summary>
    /// Lower-cased copy of the email with a unique index, so "Ana@X.com" and "ana@x.com" are the same customer
    /// (US-09 AC2) no matter which database collation is in use.
    /// </summary>
    public string EmailNormalized { get; private set; } = null!;

    public string Phone { get; private set; } = null!;
    public DateTimeOffset JoinedAt { get; private set; }

    private Customer() { }

    public static Customer SignUp(string fullName, Email email, string phone, DateTimeOffset joinedAt) => new()
    {
        FullName = fullName.Trim(),
        Email = email,
        EmailNormalized = email.Normalized,
        Phone = phone.Trim(),
        JoinedAt = joinedAt
    };
}
