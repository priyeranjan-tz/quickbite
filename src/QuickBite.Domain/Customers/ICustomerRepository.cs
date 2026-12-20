using QuickBite.Domain.SharedKernel;

namespace QuickBite.Domain.Customers;

public interface ICustomerRepository
{
    Task<bool> ExistsAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>US-09 AC2: true when another customer already uses this address, ignoring upper/lower case.</summary>
    Task<bool> EmailExistsAsync(Email email, CancellationToken cancellationToken = default);

    void Add(Customer customer);
}
