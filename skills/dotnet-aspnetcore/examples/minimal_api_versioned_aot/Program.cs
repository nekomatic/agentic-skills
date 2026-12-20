using System.Diagnostics;
using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using MinimalApiAot;

var builder = WebApplication.CreateSlimBuilder(args);

// Omit ONLY when TLS terminates at a verified ingress / service mesh.
builder.WebHost.UseKestrelHttpsConfiguration();

builder.Services.AddValidation();
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.TypeInfoResolverChain.Insert(0, OrdersJsonContext.Default);
});

builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = ctx =>
    {
        ctx.ProblemDetails.Extensions["traceId"] =
            Activity.Current?.Id ?? ctx.HttpContext.TraceIdentifier;
        if (!builder.Environment.IsDevelopment())
        {
            ctx.ProblemDetails.Detail = null;
        }
    };
});

builder.Services.AddApiVersioning(options =>
{
    options.DefaultApiVersion = new ApiVersion(2, 0);
    options.AssumeDefaultVersionWhenUnspecified = false;
    options.ReportApiVersions = true;
});

builder.Services.AddAuthentication();
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build())
    .AddPolicy("OrdersAccess", policy => policy
        .RequireAuthenticatedUser()
        .RequireClaim("scope", "orders.write"));

builder.Services.AddOpenApi("v2");
builder.Services.AddSingleton<IOrderStore, InMemoryOrderStore>();

var app = builder.Build();
app.UseExceptionHandler();
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapGet("/healthz/live", () => TypedResults.Ok("ok")).AllowAnonymous().ShortCircuit();
app.MapOrdersApi();
app.Run();

internal sealed class InMemoryOrderStore : IOrderStore
{
    public ValueTask<OrderDto?> FindOwnedAsync(string subjectId, int id, CancellationToken ct) =>
        ValueTask.FromResult<OrderDto?>(null);

    public ValueTask<PagedResult<OrderDto>> ListOwnedAsync(
        string subjectId, int page, int pageSize, CancellationToken ct) =>
        ValueTask.FromResult(new PagedResult<OrderDto>([], page, pageSize, 0));

    public ValueTask<OrderDto> CreateAsync(
        string subjectId, CreateOrderRequest request, CancellationToken ct) =>
        ValueTask.FromResult(new OrderDto(1, request.Sku, request.Quantity, DateTimeOffset.UtcNow));
}

public partial class Program;
