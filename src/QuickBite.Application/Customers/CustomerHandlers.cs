using QuickBite.Application.Abstractions;
using QuickBite.Application.Common;
using QuickBite.Domain.Customers;
using QuickBite.Domain.Exceptions;
using QuickBite.Domain.SharedKernel;

namespace QuickBite.Application.Customers;

/// <summary>US-09: register a customer; the same email (any capitalisation) cannot register twice.</summary>
public sealed class SignUpCustomerHandler(
    ICustomerRepository customers,
    ICustomerQueries queries,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<CustomerResponse> HandleAsync(SignUpRequest request, CancellationToken cancellationToken)
    {
        var email = Email.Create(request.Email);

        // Friendly fast path. The unique index on EmailNormalized is what actually guarantees it when two
        // sign-ups race; the unit of work turns that violation into the same ConflictException.
        if (await customers.EmailExistsAsync(email, cancellationToken))
            throw new ConflictException($"A customer with email '{email.Value}' already exists.", "duplicate_email");

        var customer = Customer.SignUp(request.FullName, email, request.Phone, clock.GetUtcNow());
        customers.Add(customer);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return await queries.GetAsync(customer.Id, cancellationToken)
            ?? throw new NotFoundException(nameof(Customer), customer.Id);
    }
}

public sealed class GetCustomerHandler(ICustomerQueries queries)
{
    public async Task<CustomerResponse> HandleAsync(int id, CancellationToken cancellationToken)
        => await queries.GetAsync(id, cancellationToken) ?? throw new NotFoundException(nameof(Customer), id);
}
