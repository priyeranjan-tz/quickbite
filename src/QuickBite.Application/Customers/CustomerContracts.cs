using System.ComponentModel.DataAnnotations;
using QuickBite.Domain.Customers;
using QuickBite.Domain.SharedKernel;

namespace QuickBite.Application.Customers;

public sealed class SignUpRequest
{
    [Required, StringLength(Customer.FullNameMaxLength)]
    public string FullName { get; init; } = "";

    [Required, StringLength(Domain.SharedKernel.Email.MaxLength), EmailAddress]
    public string Email { get; init; } = "";

    // \A...\z (not ^...$) so a trailing newline cannot sneak through; [0-9] so only ASCII digits count.
    [Required, RegularExpression(@"\A[0-9]{10}\z", ErrorMessage = "Phone must be exactly 10 digits.")]
    public string Phone { get; init; } = "";
}

public sealed record CustomerResponse(int Id, string FullName, string Email, string Phone, DateTimeOffset JoinedAt);

/// <summary>Read side of the customer use cases. Implemented in Infrastructure.</summary>
public interface ICustomerQueries
{
    Task<CustomerResponse?> GetAsync(int id, CancellationToken cancellationToken);
}
