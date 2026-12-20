using FastEndpoints;
using FastEndpointsSlice;

var builder = WebApplication.CreateSlimBuilder(args);
builder.WebHost.UseKestrelHttpsConfiguration();

builder.Services.AddAuthentication();
builder.Services.AddAuthorizationBuilder()
    .AddPolicy("OrdersWrite", policy => policy
        .RequireAuthenticatedUser()
        .RequireClaim("scope", "orders.write"));

builder.Services.AddFastEndpoints(options =>
{
    options.SourceGeneratorDiscoveredTypes = DiscoveredTypes.All;
    options.GenericProcessorTypes = GenericProcessorTypes.All;
});

builder.Services.AddScoped<IOrderWriter, StubOrderWriter>();

var app = builder.Build();
app.UseAuthentication();
app.UseAuthorization();
app.UseFastEndpoints(config =>
{
    config.Serializer.Options.TypeInfoResolverChain.Insert(0, OrdersSerializerContext.Default);
});

app.MapGet("/healthz/live", () => TypedResults.Ok("ok")).AllowAnonymous().ShortCircuit();
app.Run();

internal sealed class StubOrderWriter : IOrderWriter
{
    public Task<Guid> CreateAsync(CreateOrderRequest request, CancellationToken ct) =>
        Task.FromResult(Guid.NewGuid());
}
