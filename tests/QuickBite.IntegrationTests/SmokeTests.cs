using System.Net;
using QuickBite.IntegrationTests.Infrastructure;

namespace QuickBite.IntegrationTests;

[Collection(ApiCollection.Name)]
public class SmokeTests(ApiFactory factory)
{
    [Fact]
    public async Task Api_starts_against_a_real_postgres_with_migrations_applied()
    {
        var client = factory.CreateApiClient();

        var response = await client.GetAsync("/api/restaurants");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
