using QuickBite.Application.Common;
using QuickBite.Domain.Restaurants;
using QuickBite.Infrastructure.Persistence;

namespace QuickBite.UnitTests.Application;

public class PagingTests
{
    private static IQueryable<Restaurant> SeedRestaurants(int count)
    {
        var db = TestData.NewDb();
        for (var i = 1; i <= count; i++)
            db.Restaurants.Add(Restaurant.Onboard($"Restaurant {i:00}", "Pune", TestData.Now));
        db.SaveChanges();
        return db.Restaurants.OrderBy(r => r.Name);
    }

    [Fact]
    public async Task First_page_has_page_size_items_and_correct_totals()
    {
        var result = await SeedRestaurants(25).ToPagedResultAsync(page: 1, pageSize: 10);

        Assert.Equal(10, result.Items.Count);
        Assert.Equal(25, result.TotalCount);
        Assert.Equal(3, result.TotalPages);
        Assert.Equal(1, result.Page);
        Assert.Equal(10, result.PageSize);
        Assert.Equal("Restaurant 01", result.Items[0].Name);
    }

    [Fact]
    public async Task Last_page_holds_the_remainder()
    {
        var result = await SeedRestaurants(25).ToPagedResultAsync(page: 3, pageSize: 10);

        Assert.Equal(5, result.Items.Count);
        Assert.Equal("Restaurant 21", result.Items[0].Name);
    }

    [Fact]
    public async Task Exact_multiple_does_not_create_an_extra_page()
    {
        var result = await SeedRestaurants(20).ToPagedResultAsync(page: 2, pageSize: 10);

        Assert.Equal(2, result.TotalPages);
        Assert.Equal(10, result.Items.Count);
    }

    [Fact]
    public async Task Page_past_the_end_is_empty_but_still_reports_totals()
    {
        var result = await SeedRestaurants(5).ToPagedResultAsync(page: 9, pageSize: 10);

        Assert.Empty(result.Items);
        Assert.Equal(5, result.TotalCount);
        Assert.Equal(1, result.TotalPages);
    }

    [Fact]
    public async Task Empty_source_has_zero_pages()
    {
        var result = await SeedRestaurants(0).ToPagedResultAsync(page: 1, pageSize: 10);

        Assert.Empty(result.Items);
        Assert.Equal(0, result.TotalCount);
        Assert.Equal(0, result.TotalPages);
    }

    [Fact]
    public async Task Pages_do_not_overlap_or_skip_rows()
    {
        var source = SeedRestaurants(23);
        var names = new List<string>();
        for (var page = 1; page <= 3; page++)
            names.AddRange((await source.ToPagedResultAsync(page, 8)).Items.Select(r => r.Name));

        Assert.Equal(23, names.Count);
        Assert.Equal(23, names.Distinct().Count());
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(1, 0)]
    public async Task Invalid_page_arguments_are_rejected(int page, int pageSize)
        => await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => SeedRestaurants(1).ToPagedResultAsync(page, pageSize));

    [Fact]
    public async Task OrderByDirection_sorts_ascending_and_descending()
    {
        var source = SeedRestaurants(3);

        var asc = await source.OrderByDirection(r => r.Name, SortDirection.Asc).ToPagedResultAsync(1, 10);
        var desc = await source.OrderByDirection(r => r.Name, SortDirection.Desc).ToPagedResultAsync(1, 10);

        Assert.Equal("Restaurant 01", asc.Items[0].Name);
        Assert.Equal("Restaurant 03", desc.Items[0].Name);
    }
}
