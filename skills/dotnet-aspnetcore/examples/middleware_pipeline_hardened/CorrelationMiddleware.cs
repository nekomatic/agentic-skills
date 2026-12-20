using Microsoft.Extensions.Options;

namespace HardenedPipeline;

internal sealed class CorrelationOptions
{
    public string HeaderName { get; init; } = "X-Correlation-Id";
    public int MaxHeaderLength { get; init; } = 64;
}

internal sealed class CorrelationMiddleware(
    IOptions<CorrelationOptions> options,
    ILogger<CorrelationMiddleware> logger) : IMiddleware
{
    public async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        var headerName = options.Value.HeaderName;
        var candidate = context.Request.Headers[headerName].FirstOrDefault();
        var correlationId = string.IsNullOrWhiteSpace(candidate)
            || candidate.Length > options.Value.MaxHeaderLength
            ? context.TraceIdentifier
            : candidate;

        context.Response.OnStarting(() =>
        {
            context.Response.Headers.TryAdd(headerName, correlationId);
            return Task.CompletedTask;
        });

        using (logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = correlationId }))
        {
            await next(context);
        }
    }
}
