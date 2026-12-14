using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using QuickBite.Api.Common;

namespace QuickBite.IntegrationTests;

/// <summary>
/// Test-only: appends /test/throw/{kind} to the end of the app's pipeline so tests can prove that
/// the real middleware (UseExceptionHandler + GlobalExceptionHandler) turns exceptions into responses.
/// </summary>
internal sealed class ThrowingEndpointStartupFilter : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        next(app);
        app.Map("/test/throw", branch => branch.Run(context => throw (context.Request.Path.Value?.Trim('/') switch
        {
            "notfound" => new NotFoundException("Order", 42),
            "conflict" => new ConflictException("Order 42 is Delivered and can no longer change."),
            "rule" => new BusinessRuleException("Restaurant 5 is closed."),
            _ => (Exception)new InvalidOperationException("secret internals"),
        })));
    };
}
