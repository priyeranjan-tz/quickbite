namespace QuickBite.Domain.Restaurants;

/// <summary>
/// Port owned by the Domain: what the business needs from storage, in business words. The implementation lives in
/// Infrastructure. There is no <c>Update</c>: a loaded aggregate is tracked, so changes are saved by the unit of work.
/// </summary>
public interface IRestaurantRepository
{
    Task<Restaurant?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<bool> ExistsAsync(int id, CancellationToken cancellationToken = default);
    void Add(Restaurant restaurant);
}
