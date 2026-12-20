using System.Net;
using QuickBite.Application.Customers;
using QuickBite.IntegrationTests.Infrastructure;

namespace QuickBite.IntegrationTests;

/// <summary>US-09.</summary>
[Collection(ApiCollection.Name)]
public class CustomerEndpointsTests
{
    private readonly QuickBiteClient _api;

    public CustomerEndpointsTests(ApiFactory factory) => _api = new QuickBiteClient(factory.CreateApiClient());

    private static string NewEmail() => $"{Guid.NewGuid():N}@example.com";

    [Fact]
    public async Task Signing_up_returns_201_and_records_the_join_time()
    {
        var before = DateTimeOffset.UtcNow.AddMinutes(-1);
        var email = NewEmail();

        var response = await _api.PostAsync("/api/customers", new { fullName = "Asha Verma", email, phone = "9876543210" });

        var customer = await QuickBiteClient.Ok<CustomerResponse>(response, HttpStatusCode.Created);
        Assert.Equal(("Asha Verma", email, "9876543210"), (customer.FullName, customer.Email, customer.Phone));
        Assert.True(customer.JoinedAt > before);
        Assert.EndsWith($"/api/customers/{customer.Id}", response.Headers.Location!.AbsolutePath);
    }

    [Theory]
    [InlineData("", "a@example.com", "9876543210")]           // name missing
    [InlineData("Asha", "", "9876543210")]                    // email missing
    [InlineData("Asha", "not-an-email", "9876543210")]
    [InlineData("Asha", "no-at-sign.example.com", "9876543210")]
    [InlineData("Asha", "a@example.com", "")]                 // phone missing
    [InlineData("Asha", "a@example.com", "987654321")]        // 9 digits
    [InlineData("Asha", "a@example.com", "98765432101")]      // 11 digits
    [InlineData("Asha", "a@example.com", "98765abcde")]
    [InlineData("Asha", "a@example.com", "+919876543210")]
    public async Task Invalid_sign_ups_are_a_400(string fullName, string email, string phone)
        => await QuickBiteClient.AssertStatusAsync(
            await _api.PostAsync("/api/customers", new { fullName, email, phone }), HttpStatusCode.BadRequest);

    [Fact]
    public async Task Missing_properties_are_a_400()
        => await QuickBiteClient.AssertStatusAsync(await _api.PostAsync("/api/customers", new { fullName = "Only a name" }), HttpStatusCode.BadRequest);

    [Theory]
    [InlineData("same")]
    [InlineData("upper")]
    [InlineData("lower")]
    [InlineData("mixed")]
    public async Task An_email_can_be_registered_only_once_in_any_mix_of_case(string variant)
    {
        var original = $"Mixed.Case.{Guid.NewGuid():N}@Example.com";
        await _api.NewCustomerAsync(original);

        var again = variant switch
        {
            "upper" => original.ToUpperInvariant(),
            "lower" => original.ToLowerInvariant(),
            "mixed" => string.Concat(original.Select((c, i) => i % 2 == 0 ? char.ToUpperInvariant(c) : char.ToLowerInvariant(c))),
            _ => original
        };
        var response = await _api.PostAsync("/api/customers", new { fullName = "Someone Else", email = again, phone = "9123456780" });

        Assert.Equal("duplicate_email", await QuickBiteClient.CodeAsync(response, HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task A_conflicting_sign_up_creates_nothing_and_a_different_email_still_works()
    {
        var email = NewEmail();
        var first = await _api.NewCustomerAsync(email);
        await _api.PostAsync("/api/customers", new { fullName = "Dup", email = email.ToUpperInvariant(), phone = "9123456780" });

        var second = await _api.NewCustomerAsync(NewEmail());

        Assert.NotEqual(first.Id, second.Id);
        Assert.Equal("Asha Verma", (await _api.GetAsync<CustomerResponse>($"/api/customers/{first.Id}")).FullName);
    }

    [Fact]
    public async Task Simultaneous_sign_ups_with_the_same_email_produce_exactly_one_customer()
    {
        var email = NewEmail();

        var responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(i =>
            _api.PostAsync("/api/customers", new { fullName = $"Racer {i}", email = i % 2 == 0 ? email : email.ToUpperInvariant(), phone = "9123456780" })));

        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(7, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict)); // never a 500
    }

    [Fact]
    public async Task Unknown_customer_is_a_404()
        => await QuickBiteClient.AssertStatusAsync(await _api.GetAsync("/api/customers/999999"), HttpStatusCode.NotFound);
}
