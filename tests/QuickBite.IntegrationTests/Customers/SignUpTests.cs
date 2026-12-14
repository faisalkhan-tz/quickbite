using System.Net;
using System.Net.Http.Json;
using QuickBite.Api.Customers;

namespace QuickBite.IntegrationTests.Customers;

[Collection("api")]
public sealed class SignUpTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    private static string UniqueEmail(string user = "asha") => $"{user}.{Guid.NewGuid():N}@example.com";

    private Task<HttpResponseMessage> SignUpAsync(object body) => _client.PostAsJsonAsync("/api/customers", body);

    [Fact]
    public async Task Signs_up_and_records_join_time()
    {
        var email = UniqueEmail();

        var response = await SignUpAsync(new { fullName = "Asha Rao", email, phone = "9876543210" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var customer = (await response.Content.ReadFromJsonAsync<CustomerResponse>(TestData.Json))!;
        Assert.True(customer.Id > 0);
        Assert.Equal("Asha Rao", customer.FullName);
        Assert.Equal(email, customer.Email);
        Assert.Equal("9876543210", customer.Phone);
        Assert.InRange(customer.JoinedAt, DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddMinutes(1));
        Assert.EndsWith($"/api/customers/{customer.Id}", response.Headers.Location?.ToString());

        var fetched = await _client.GetFromJsonAsync<CustomerResponse>(response.Headers.Location, TestData.Json);
        Assert.Equal(customer, fetched);
    }

    public static TheoryData<object> MissingFields => new()
    {
        new { email = UniqueEmail(), phone = "9876543210" },
        new { fullName = "Asha Rao", phone = "9876543210" },
        new { fullName = "Asha Rao", email = UniqueEmail() },
        new { fullName = "  ", email = UniqueEmail(), phone = "9876543210" },
        new { fullName = new string('a', 101), email = UniqueEmail(), phone = "9876543210" },
    };

    [Theory]
    [MemberData(nameof(MissingFields))]
    public async Task Rejects_missing_or_overlong_fields(object body)
    {
        var response = await SignUpAsync(body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("not-an-email")]
    [InlineData("asha@")]
    [InlineData("@example.com")]
    [InlineData("asha rao@example.com")]
    [InlineData("asha@example")]
    [InlineData("asha@@example.com")]
    public async Task Rejects_invalid_email(string email)
    {
        var response = await SignUpAsync(new { fullName = "Asha Rao", email, phone = "9876543210" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("12345")]
    [InlineData("12345678901")]
    [InlineData("98765abcde")]
    [InlineData("98765 43210")]
    [InlineData("+919876543210")]
    [InlineData("١٢٣٤٥٦٧٨٩٠")] // ten Arabic-Indic digits: not the ASCII digits 0-9
    public async Task Rejects_bad_phone(string phone)
    {
        var response = await SignUpAsync(new { fullName = "Asha Rao", email = UniqueEmail(), phone });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Rejects_duplicate_email_any_case()
    {
        var id = Guid.NewGuid().ToString("N");
        var first = await SignUpAsync(new { fullName = "Asha Rao", email = $"Asha.{id}@Example.com", phone = "9876543210" });

        var second = await SignUpAsync(new { fullName = "Another Asha", email = $"asha.{id}@EXAMPLE.COM", phone = "9123456780" });

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal("application/problem+json", second.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Duplicate_email_with_surrounding_spaces_is_still_a_conflict()
    {
        var email = UniqueEmail();
        await SignUpAsync(new { fullName = "Asha Rao", email, phone = "9876543210" });

        var second = await SignUpAsync(new { fullName = "Asha Rao", email = $"  {email.ToUpperInvariant()}  ", phone = "9876543210" });

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task Simultaneous_sign_ups_with_the_same_email_create_one_customer()
    {
        var email = UniqueEmail();
        var body = new { fullName = "Asha Rao", email, phone = "9876543210" };

        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => SignUpAsync(body)));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.All(responses.Where(r => r.StatusCode != HttpStatusCode.Created),
            r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
    }

    [Fact]
    public async Task Unknown_customer_returns_404()
    {
        var response = await _client.GetAsync("/api/customers/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
