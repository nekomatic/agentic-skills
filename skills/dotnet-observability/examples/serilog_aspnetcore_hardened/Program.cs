using Serilog;
using Serilog.Events;

// Two-stage bootstrap captures host-build and DI failures before the container starts.
Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Override("Microsoft.AspNetCore", LogEventLevel.Warning)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    builder.Services.AddSerilog((services, loggerConfig) => loggerConfig
        .ReadFrom.Configuration(builder.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext()
        .Enrich.With<TraceCorrelationEnricher>()
        .Destructure.With<CustomerRedactionPolicy>()
        .Destructure.ToMaximumDepth(4)
        .Destructure.ToMaximumStringLength(1024)
        .Destructure.ToMaximumCollectionCount(20));

    var app = builder.Build();

    app.UseSerilogRequestLogging(options =>
    {
        options.IncludeQueryInRequestPath = false;
        options.MessageTemplate =
            "HTTP {RequestMethod} {RequestPath} responded {StatusCode} in {Elapsed:0.000} ms";

        options.GetLevel = static (httpContext, elapsedMs, ex) =>
        {
            if (ex is not null || httpContext.Response.StatusCode >= 500)
            {
                return LogEventLevel.Error;
            }

            if (httpContext.Request.Path.StartsWithSegments("/healthz"))
            {
                return LogEventLevel.Verbose;
            }

            return elapsedMs > 5_000
                ? LogEventLevel.Warning
                : LogEventLevel.Information;
        };

        options.EnrichDiagnosticContext = static (diagnosticContext, httpContext) =>
        {
            diagnosticContext.Set("RequestHost", httpContext.Request.Host.Value);
            diagnosticContext.Set(
                "EndpointName",
                httpContext.GetEndpoint()?.DisplayName ?? "unknown");
        };
    });

    app.MapGet("/customers/{code}", static (string code, Serilog.ILogger logger) =>
    {
        var customer = new CustomerPayload(code, "synthetic@example.invalid", "000-00-0000");
        logger.Information("Customer loaded {@Customer}", customer);
        return Results.Ok(new { customer.CustomerCode });
    });

    await app.RunAsync();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Host terminated unexpectedly");
    throw;
}
finally
{
    await Log.CloseAndFlushAsync();
}
