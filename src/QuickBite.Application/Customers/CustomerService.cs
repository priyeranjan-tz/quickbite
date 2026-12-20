using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using QuickBite.Application.Abstractions;
using QuickBite.Domain.Entities;
using QuickBite.Domain.Exceptions;

namespace QuickBite.Application.Customers;

public interface ICustomerService
{
    Task<CustomerResponse> SignUpAsync(SignUpRequest request, CancellationToken ct);
    Task<CustomerResponse> GetAsync(int id, CancellationToken ct);
}

public sealed class CustomerService(
    IQuickBiteDbContext db,
    TimeProvider clock,
    ILogger<CustomerService> logger) : ICustomerService
{
    public async Task<CustomerResponse> SignUpAsync(SignUpRequest request, CancellationToken ct)
    {
        // Friendly fast path. The unique index on EmailNormalized is what actually guarantees it when two
        // sign-ups race; the DbContext turns that violation into the same ConflictException.
        var normalized = Customer.NormalizeEmail(request.Email);
        if (await db.Customers.AnyAsync(c => c.EmailNormalized == normalized, ct))
            throw new ConflictException($"A customer with email '{request.Email.Trim()}' already exists.", "duplicate_email");

        var customer = Customer.SignUp(request.FullName, request.Email, request.Phone, clock.GetUtcNow());
        db.Customers.Add(customer);
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Customer {CustomerId} signed up", customer.Id);
        return await GetAsync(customer.Id, ct);
    }

    public async Task<CustomerResponse> GetAsync(int id, CancellationToken ct)
    {
        var customer = await db.Customers.AsNoTracking()
            .Where(c => c.Id == id)
            .Select(CustomerResponse.Projection)
            .SingleOrDefaultAsync(ct);

        return customer ?? throw new NotFoundException(nameof(Customer), id);
    }
}
