namespace QuickBite.Domain.Entities;

public class Customer
{
    public const int FullNameMaxLength = 100;
    public const int EmailMaxLength = 254;
    public const int PhoneLength = 10;

    public int Id { get; private set; }
    public string FullName { get; private set; } = null!;
    public string Email { get; private set; } = null!;

    /// <summary>
    /// Lower-cased copy of the email with a unique index, so "Ana@X.com" and "ana@x.com" are the same customer
    /// (US-09 AC2) no matter which database collation is in use.
    /// </summary>
    public string EmailNormalized { get; private set; } = null!;

    public string Phone { get; private set; } = null!;
    public DateTimeOffset JoinedAt { get; private set; }

    private Customer() { }

    public static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    public static Customer SignUp(string fullName, string email, string phone, DateTimeOffset joinedAt) => new()
    {
        FullName = fullName.Trim(),
        Email = email.Trim(),
        EmailNormalized = NormalizeEmail(email),
        Phone = phone.Trim(),
        JoinedAt = joinedAt
    };
}
