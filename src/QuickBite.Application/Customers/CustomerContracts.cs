using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using QuickBite.Domain.Entities;

namespace QuickBite.Application.Customers;

public sealed class SignUpRequest
{
    [Required, StringLength(Customer.FullNameMaxLength)]
    public string FullName { get; init; } = "";

    [Required, StringLength(Customer.EmailMaxLength), EmailAddress]
    public string Email { get; init; } = "";

    // \A...\z (not ^...$) so a trailing newline cannot sneak through; [0-9] so only ASCII digits count.
    [Required, RegularExpression(@"\A[0-9]{10}\z", ErrorMessage = "Phone must be exactly 10 digits.")]
    public string Phone { get; init; } = "";
}

public sealed record CustomerResponse(int Id, string FullName, string Email, string Phone, DateTimeOffset JoinedAt)
{
    public static readonly Expression<Func<Customer, CustomerResponse>> Projection = c => new CustomerResponse(
        c.Id, c.FullName, c.Email, c.Phone, c.JoinedAt);
}
