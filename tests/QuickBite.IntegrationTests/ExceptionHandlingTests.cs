using System.Net;
using System.Text.Json;

namespace QuickBite.IntegrationTests;

[Collection("api")]
public sealed class ExceptionHandlingTests(ApiFactory factory)
{
    [Theory]
    [InlineData("notfound", HttpStatusCode.NotFound)]
    [InlineData("conflict", HttpStatusCode.Conflict)]
    [InlineData("rule", HttpStatusCode.UnprocessableEntity)]
    [InlineData("boom", HttpStatusCode.InternalServerError)]
    public async Task Exceptions_thrown_in_the_pipeline_become_problem_responses(string kind, HttpStatusCode expected)
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync($"/test/throw/{kind}");

        Assert.Equal(expected, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal((int)expected, body.GetProperty("status").GetInt32());
        Assert.DoesNotContain("secret internals", body.GetRawText());
    }
}
