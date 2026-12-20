namespace QuickBite.Domain.Menu;

public interface IDishRepository
{
    Task<Dish?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>The dishes that exist among <paramref name="ids"/>, whichever restaurant they belong to.</summary>
    Task<IReadOnlyList<Dish>> GetByIdsAsync(IReadOnlyCollection<int> ids, CancellationToken cancellationToken = default);

    void Add(Dish dish);
}
