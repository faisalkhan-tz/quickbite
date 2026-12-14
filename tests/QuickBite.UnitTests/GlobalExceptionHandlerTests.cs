using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using QuickBite.Api.Common;

namespace QuickBite.UnitTests;

public sealed class GlobalExceptionHandlerTests
{
    public static TheoryData<Exception, int> Mappings => new()
    {
        { new NotFoundException("Restaurant", 7), 404 },
        { new ConflictException("Order 3 is Delivered and can no longer change."), 409 },
        { new BusinessRuleException("Restaurant 5 is closed."), 422 },
        { new InvalidOperationException("secret internals"), 500 },
    };

    [Theory]
    [MemberData(nameof(Mappings))]
    public async Task Handler_maps_exceptions_to_status_codes(Exception exception, int expectedStatus)
    {
        var (handled, context, _) = await HandleAsync(exception);

        Assert.True(handled);
        Assert.Equal(expectedStatus, context.Response.StatusCode);
    }

    [Fact]
    public async Task Domain_exception_message_is_the_problem_detail()
    {
        var (_, _, body) = await HandleAsync(new NotFoundException("Restaurant", 7));

        Assert.Equal("Restaurant 7 was not found.", body.GetProperty("detail").GetString());
        Assert.Equal(404, body.GetProperty("status").GetInt32());
    }

    [Fact]
    public async Task Unexpected_exception_does_not_leak_its_message()
    {
        var (_, _, body) = await HandleAsync(new InvalidOperationException("secret internals"));

        Assert.DoesNotContain("secret internals", body.GetRawText());
        Assert.Equal(500, body.GetProperty("status").GetInt32());
    }

    [Fact]
    public async Task Business_rule_extensions_are_copied_to_the_problem()
    {
        var exception = new BusinessRuleException(
            "Dishes 4, 9 cannot be ordered.",
            new Dictionary<string, object?> { ["problemDishIds"] = new[] { 4, 9 } });

        var (_, _, body) = await HandleAsync(exception);

        Assert.Equal([4, 9], body.GetProperty("problemDishIds").EnumerateArray().Select(e => e.GetInt32()));
    }

    private static async Task<(bool Handled, HttpContext Context, JsonElement Body)> HandleAsync(Exception exception)
    {
        var services = new ServiceCollection().AddLogging().AddProblemDetails().BuildServiceProvider();
        var context = new DefaultHttpContext { RequestServices = services };
        context.Response.Body = new MemoryStream();
        var handler = new GlobalExceptionHandler(
            services.GetRequiredService<IProblemDetailsService>(),
            NullLogger<GlobalExceptionHandler>.Instance);

        var handled = await handler.TryHandleAsync(context, exception, CancellationToken.None);

        context.Response.Body.Position = 0;
        var body = await JsonSerializer.DeserializeAsync<JsonElement>(context.Response.Body);
        return (handled, context, body);
    }
}
