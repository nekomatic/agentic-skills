# Middleware Pipelines & Native AOT Publishing (<= .NET 10)

- **Domain**: `aspnetcore`
- **Target Scope**: ASP.NET Core HTTP/Kestrel/I/O pipelines and Native AOT (`<PublishAot>true</PublishAot>`) on `.NET 8`, `.NET 9`, and `.NET 10` (strictly excluding `.NET 11+`)
- **Side**: Server-side ASP.NET Core C# (with shared client pipeline symmetry notes)
- **Justification Rubric**: [Stage 3 Methodology](../../methodology.md) (5-Pillar Rubric)
- **Primary Evidence**: `INV-002/01`, `INV-003/01`, `INV-003/03`, `INV-004/03`, `INV-005/01`, `INV-007/01`

## 1. Context & When to Apply

Use this guide when ordering ASP.NET Core middleware, implementing custom HTTP or endpoint-scoped middleware, hardening body parsing/decompression, scoping background work safely, or migrating `.NET 8--10` microservices to Native AOT (`<PublishAot>true</PublishAot>`).

**Three Distinct Pipelines**: Clarify whether work belongs in (1) the HTTP Request Pipeline (`RequestDelegate`), (2) Kestrel's Connection Pipeline (`ConnectionDelegate`, L4/L7 prior to HTTP parsing), or (3) `System.IO.Pipelines` (`PipeReader`/`PipeWriter` backing `BodyReader`/`BodyWriter`).

**Version & Licensing Notes**:
- `.NET 10` obsoletes `ForwardedHeadersOptions.KnownNetworks` (`ASPDEPR005`) in favor of `KnownIPNetworks` (`System.Net.IPNetwork`), and enables `Json+PipeReader` deserialization automatically (`UseStreamBasedJsonParsing` switch if custom converters fail on `HasValueSequence`).
- All `.NET 11+` targets (e.g., `zstd` compression, upstream `net11.0` TFMs in `Mapperly`, `Immediate.Apis`, `Pure.DI`, `FastEndpoints`) are excluded. All cited libraries (`Mapperly`, `martinothamar/Mediator`, `Immediate.Apis`, `Pure.DI`, `FastEndpoints`, `Scrutor`) are MIT or Apache-2.0.

## 2. Decision & Justification Matrix ([+] vs. [ ] vs. [-])

| ID | Status | Pattern | Primary Pillar Driver | Evidence / Counter-Evidence |
| --- | --- | --- | --- | --- |
| BP-01 | `[+]` | Canonical Middleware Order & `.NET 10` `KnownIPNetworks` | Security, Correctness | `AspNetCore.Docs` `middleware/index.md` L338-L494, `INV-003/01`, `INV-004/03` P08 |
| BP-02 | `[+]` | Factory-Activated `IMiddleware` for Scoped/Typed Middleware | Correctness, Maintainability/AOT | `AspNetCore.Docs` `FactoryActivatedMiddleware.cs` (`INV-003/01` P03) |
| BP-03 | `[+]` | Request Decompression with `MaxRequestBodySize` & Error Mapping | Security (Zip-Bomb), Performance | `AspNetCore.Docs` `request-decompression/7.x/Program.cs` (`INV-003/01` P06) |
| BP-04 | `[+]` | `CreateSlimBuilder` + RDG + `JsonSerializerContext` + Config Gen | Performance, Security, AOT, Cost | `AspNetCore.Docs` `aot/samples/10.0/rdg`, `FastEndpoints` `NativeAotChecker.csproj` (`INV-003/03` P01/P02) |
| BP-05 | `[+]` | Zero-Reflection Stack (`Immediate.Apis` + `Mediator` + `Mapperly`) | Performance, Maintainability/AOT | `martinothamar/Mediator`, `riok/mapperly`, `Immediate.Apis` (`INV-003/03` P05-P10) |
| BP-06 | `[+]` | Async Streaming Body Reads (`PipeReader`) & `IServiceScopeFactory` | Correctness, Concurrency, Memory | `AspNetCore.Docs` `MyFirstController.cs`, `FireAndForgetSecondController.cs` (`INV-002/01` P08/P09) |
| CP-01 | `[ ]` | Convention Middleware (`UseMiddleware<T>`) & `UseWhen` Branching | Maintainability vs. AOT/Lifetime | `ConventionalMiddleware.cs`, `middleware/index.md` (`INV-003/01` P01/P02) |
| CP-02 | `[ ]` | `<InvariantGlobalization>true</InvariantGlobalization>` for AOT | Cost/Size vs. Localization Correctness | `NativeAotChecker.csproj` (`INV-003/03` P02) |
| CP-03 | `[ ]` | `Pure.DI` Compile-Time Composition Root (`DI.Setup`) | Performance/AOT vs. Ecosystem Friction | `DevTeam/Pure.DI` `MinimalWebAPI/Composition.cs` (`INV-007/01` P09) |
| AP-01 | `[-]` | Misordered Security Middleware & `KnownNetworks` (`ASPDEPR005`) | Security (CORS/Auth Bypass, IP Spoof) | `middleware/index.md`, `INV-003/01`, `INV-004/03` P08 |
| AP-02 | `[-]` | Captive Scoped Dependencies & Static Mutable Middleware Config | Correctness, Concurrency | `INV-003/01` P02/P04 (`AntiforgeryMiddleware.cs`), `INV-005/01` SOLID matrix |
| AP-03 | `[-]` | Sync-over-Async `ReadToEnd()`, `HttpContext` Capture & Unbounded `Task.Run` | Performance (Starvation), Reliability | `MyFirstController.cs`, `FireAndForgetSecondController.cs` (`INV-002/01` P08/P09) |
| AP-04 | `[-]` | Silencing `IL2026`/`IL3050`, Reflection Scanning (`Scrutor.Scan`/`Carter`) & EF Core AOT | Correctness (Runtime Crash), AOT | `INV-003/03` pitfalls & matrix, `Scrutor` `ReflectionExtensions.cs` L226 (`INV-005/01` P01) |
| AP-05 | `[-]` | Mutating Response After `HasStarted`, `DisableRequestSizeLimit` & No-TLS Slim Host | Correctness, Security (DoS / MITM) | `middleware/index.md` L124-L129, `native-aot.md` L214-L215 (`INV-003/01` P01/P06, `INV-003/03` P01) |

## 3. Recommended Best Practices ([+]) & Conditional Patterns ([ ])

### BP-01: Canonical Middleware Order & `.NET 10` `KnownIPNetworks`

- **Why Best Practice**:
  1. *Correctness & Concurrency*: `UseRouting` attaches endpoint metadata (`[Authorize]`, `[EnableCors]`, `[EnableRateLimiting]`) needed by downstream middleware. Running `UseForwardedHeaders` first ensures scheme/IP normalization applies uniformly to HSTS, OIDC redirects, and rate-limit partitions.
  2. *Security*: Putting `UseCors` before `UseAuthentication`/`UseAuthorization`/`UseOutputCache` ensures preflight `OPTIONS` succeed and prevents cross-origin cache poisoning. Restricting `KnownIPNetworks` (`System.Net.IPNetwork`) to exact proxy CIDRs blocks spoofed `X-Forwarded-For` headers.
  3. *Performance & Memory*: `MapStaticAssets()` short-circuits before auth/rate-limiting overhead where appropriate.
  4. *Maintainability & AOT*: Explicit ordering eliminates subtle `WebApplication` auto-insertion surprises once `UseCors` is added (`includes/middleware8.md` L44-L50) and avoids `.NET 10` `ASPDEPR005` warnings.
  5. *Ops, Licensing & Cost*: Prevents false-positive rate-limit lockouts of shared NAT/proxy IPs and broken OIDC HTTPS callbacks behind load balancers.
- **Why Not Alternatives**: Relying on implicit middleware insertion breaks as soon as custom ordering (`UseCors`, `UseRateLimiter`, `UseOutputCache`) is introduced. Using `KnownNetworks` triggers `ASPDEPR005` in `.NET 10`.

```csharp
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
    options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse("10.0.0.0/24"));
    options.ForwardLimit = 1;
});

var app = builder.Build();
app.UseForwardedHeaders();
app.UseExceptionHandler();
if (!app.Environment.IsDevelopment()) { app.UseHsts(); }
app.UseRouting();
app.UseCors("SpaCors");
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();
app.UseRateLimiter();
app.UseOutputCache();
app.UseRequestDecompression();
app.MapControllers();
```

### BP-02: Factory-Activated `IMiddleware` for Scoped/Typed Middleware

- **Why Best Practice**:
  1. *Correctness & Concurrency*: Enforces `InvokeAsync(HttpContext, RequestDelegate)` at compile time and resolves the instance per request via `IMiddlewareFactory`, eliminating captive-dependency bugs when injecting scoped services (`DbContext`, per-request trackers) into constructors.
  2. *Security*: Prevents cross-request data leaks caused by accidentally storing scoped or mutable request state on singleton convention middleware.
  3. *Performance & Memory*: Avoids reflection-based `Invoke`/`InvokeAsync` method discovery and parameter-binding stubs at startup.
  4. *Maintainability & AOT*: Works cleanly with Native AOT, third-party DI containers, and explicit `IOptions<T>` configuration (no static mutable fields).
  5. *Ops, Licensing & Cost*: Built-in ASP.NET Core interface; validates cleanly under `ValidateScopes = true` in CI.
- **Why Not Alternatives**: Convention middleware (`UseMiddleware<T>`) is singleton-constructed and discovers `InvokeAsync` via runtime reflection, causing typos to fail only at runtime. Inline `app.Use(...)` lambdas do not scale for testable, multi-dependency cross-cutting modules.

```csharp
public sealed class CorrelationMiddleware(
    IOptions<CorrelationOptions> options,
    ILogger<CorrelationMiddleware> logger) : IMiddleware
{
    public async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        var header = options.Value.HeaderName;
        var id = context.Request.Headers[header].FirstOrDefault();
        if (string.IsNullOrEmpty(id) || id.Length > 64)
        {
            id = context.TraceIdentifier;
        }

        context.Response.Headers.TryAdd(header, id);
        using (logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = id }))
        {
            await next(context);
        }
    }
}
```

### BP-03: Request Decompression with `MaxRequestBodySize` & Error Mapping

- **Why Best Practice**:
  1. *Correctness & Concurrency*: Lazily wraps `HttpRequest.Body` for `br`, `deflate`, and `gzip` without eager double-buffering, stripping `Content-Encoding` before downstream handlers read the stream.
  2. *Security*: Retaining Kestrel's `MaxRequestBodySize` (or endpoint `[RequestSizeLimit]`) defeats zip-bomb DoS attacks -- ASP.NET Core aborts decompression with `InvalidOperationException` once expanded bytes exceed the limit (`request-decompression.md` L89-L107).
  3. *Performance & Memory*: Streams compressed payloads directly off the socket without staging full strings or byte arrays on the LOH.
  4. *Maintainability & AOT*: Listed Native AOT supported in `native-aot.md` (`INV-003/03`).
  5. *Ops, Licensing & Cost*: Cuts ingress bandwidth for large JSON/batch uploads while mapping malformed payloads cleanly to HTTP `400` instead of noisy `500` alerts.
- **Why Not Alternatives**: Eagerly buffering into `MemoryStream` before decompressing invites OOM DoS. Using `DisableRequestSizeLimit` removes the zip-bomb ceiling completely.

```csharp
builder.Services.AddRequestDecompression();
builder.WebHost.ConfigureKestrel(k => k.Limits.MaxRequestBodySize = 2 * 1024 * 1024);

var app = builder.Build();
app.Use(async (ctx, next) =>
{
    try
    {
        await next(ctx);
    }
    catch (Exception ex) when (ex is InvalidDataException or InvalidOperationException
        && ctx.Request.Headers.ContainsKey("Content-Encoding")
        && !ctx.Response.HasStarted)
    {
        ctx.Response.StatusCode = StatusCodes.Status400BadRequest;
        await ctx.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Malformed or oversized compressed request body."
        });
    }
});
app.UseRequestDecompression();
```

### BP-04: `CreateSlimBuilder` + RDG + `JsonSerializerContext` + Config Gen

- **Why Best Practice**:
  1. *Correctness & Concurrency*: Compile-time Roslyn generators (`RDG`, `System.Text.Json`, `EnableConfigurationBindingGenerator`) surface binding/serialization mismatches at build time instead of runtime.
  2. *Security*: Smaller trimmed native binary cuts unused assembly attack surface; explicitly configure HTTPS (`UseKestrelHttpsConfiguration()`) if TLS is not terminated at a trusted ingress.
  3. *Performance & Memory*: Eliminates JIT warmup, shrinks container RSS, and delivers sub-second cold starts for serverless/high-density Kubernetes pods.
  4. *Maintainability & AOT*: Enables `IL2026`/`IL3050` warnings early during normal builds; pair with `<TreatWarningsAsErrors>` for AOT diagnostics in CI.
  5. *Ops, Licensing & Cost*: Significant FinOps savings on scale-to-zero and horizontally scaled stateless APIs (MIT first-party `.NET 8--10`).
- **Why Not Alternatives**: `WebApplication.CreateBuilder` pulls in IIS, EventLog, regex constraints, and reflection JSON defaults that enlarge images and block Native AOT.

```xml
<PropertyGroup>
  <TargetFramework>net10.0</TargetFramework>
  <Nullable>enable</Nullable>
  <PublishAot>true</PublishAot>
  <EnableRequestDelegateGenerator>true</EnableRequestDelegateGenerator>
  <EnableConfigurationBindingGenerator>true</EnableConfigurationBindingGenerator>
  <WarningsAsErrors>$(WarningsAsErrors);IL2026;IL3050;IL2070</WarningsAsErrors>
</PropertyGroup>
```

### BP-05: Zero-Reflection Stack (`Immediate.Apis` + `Mediator` + `Mapperly`)

- **Why Best Practice**:
  1. *Correctness & Concurrency*: `Mapperly` catches unmapped DTO fields at compile time (preventing silent omission or accidental mapping of sensitive fields like `IsAdmin`), and `EnumMappingStrategy.ByName` avoids integer-value drift.
  2. *Security*: Explicit DTO mapping prevents over-posting; zero runtime `MakeGenericType`/dynamic code generation shrinks runtime risk.
  3. *Performance & Memory*: `martinothamar/Mediator` emits direct switch dispatch using `ValueTask<T>` with built-in OTel tracing/metrics; `Mapperly` emits plain property assignments with zero reflection allocations.
  4. *Maintainability & AOT*: All three are MIT or Apache-2.0 source generators verified compatible with Native AOT (`Mediator` ships `IsAotCompatible=true`).
  5. *Ops, Licensing & Cost*: Zero commercial license exposure (contrast newer upstream MediatR/AutoMapper terms noted in `INV-005/01` P02).
- **Why Not Alternatives**: Reflection-heavy stacks (`AutoMapper`, `Scrutor.Scan`, `Carter`) emit trimming warnings, allocate expression trees at startup, and break under `<PublishAot>true</PublishAot>`.

```csharp
[Mapper(EnumMappingStrategy = EnumMappingStrategy.ByName)]
public static partial class OrderMapper
{
    [MapProperty(nameof(Order.TotalCents), nameof(OrderDto.AmountCents))]
    public static partial OrderDto ToDto(Order order);
}

public sealed record OrderDto(Guid Id, long AmountCents, OrderStatusDto Status);
```

### BP-06: Async Streaming Body Reads (`PipeReader`) & `IServiceScopeFactory`

- **Why Best Practice**:
  1. *Correctness & Concurrency*: `JsonSerializer.DeserializeAsync<T>(Request.Body)` avoids sync-over-async thread-pool starvation (Kestrel disables synchronous reads). Injecting singleton `IServiceScopeFactory` and calling `CreateAsyncScope()` creates an isolated DI scope for background work so disposed request `DbContext` instances are never touched.
  2. *Security*: Streaming UTF-8 JSON deserialization avoids allocating giant intermediate `string` payloads on the LOH (mitigating OOM DoS); never rely on nullable `Request.ContentLength > N` alone (`best-practices.md` L368).
  3. *Performance & Memory*: `.NET 10` automatically uses `Json+PipeReader` in Minimal APIs/MVC (`aspnetcore-10/includes/pipe-reader.md` L7), cutting copy overhead.
  4. *Maintainability & AOT*: Cleanly separates request lifetime from background work lifetime; prefer `Channel<T>` + `BackgroundService` for durable backpressured queues.
  5. *Ops, Licensing & Cost*: Built-in BCL/ASP.NET Core APIs; avoids thread-pool exhaustion autoscaling spikes.
- **Why Not Alternatives**: `StreamReader.ReadToEnd()` blocks worker threads; `ReadToEndAsync()` allocates full body strings >= 85 KB on the LOH; capturing scoped services inside `Task.Run` throws `ObjectDisposedException`.

```csharp
app.MapPost("/api/jobs", async (
    HttpRequest request,
    ChannelWriter<JobMessage> queue,
    CancellationToken ct) =>
{
    var payload = await JsonSerializer.DeserializeAsync(
        request.Body, ApiJsonContext.Default.JobPayload, ct);

    if (payload is null)
    {
        return TypedResults.BadRequest();
    }

    await queue.WriteAsync(new JobMessage(payload.Id), ct);
    return TypedResults.Accepted($"/api/jobs/{payload.Id}");
});
```

### CP-01: Convention Middleware (`UseMiddleware<T>`) & `UseWhen` Branching

- **Apply Only When**: Writing simple, stateless HTTP middleware that has only singleton constructor dependencies (or none) and does not target strict Native AOT trimming, or conditionally executing a rejoining sub-pipeline (`UseWhen`) for a specific path/header predicate.
- **Do NOT Apply When**: Injecting scoped services into constructors, targeting strict `<PublishAot>true</PublishAot>` with zero reflection warnings, or branching around security middleware (`UseAuthentication`/`UseAuthorization`).
- **Why Conditional**: Convention middleware is ergonomic and widely understood, and `UseWhen` cleanly rejoins the main pipeline (unlike terminal `Map`/`MapWhen`), yet convention discovery relies on runtime reflection for `InvokeAsync` signatures and makes it easy to introduce captive dependencies or bypass auth ordering.

```csharp
// UseWhen rejoins the main pipeline; never bypass UseAuthentication/UseAuthorization.
app.UseWhen(
    ctx => ctx.Request.Path.StartsWithSegments("/api/diagnostics"),
    branch => branch.UseMiddleware<TimingHeaderMiddleware>());
```

### CP-02: `<InvariantGlobalization>true</InvariantGlobalization>` for AOT

- **Apply Only When**: Building internal/headless APIs, proxies, or workers where all formatting, parsing, and comparisons strictly use invariant/ASCII culture (`CultureInfo.InvariantCulture`).
- **Do NOT Apply When**: Formatting localized currencies, dates, or numbers for end users, relying on culture-aware SQL/string collation, or running security comparisons sensitive to non-ASCII casing rules (e.g., Turkish-I).
- **Why Conditional**: Dropping ICU tables trims tens of megabytes from container images and eliminates libicu OS dependencies, but silently alters string comparison, casing, and currency parsing semantics (`INV-003/03` P02).

```xml
<PropertyGroup>
  <PublishAot>true</PublishAot>
  <!-- Enable ONLY when all parsing/formatting/collation is strictly invariant. -->
  <InvariantGlobalization>true</InvariantGlobalization>
</PropertyGroup>
```

### CP-03: `Pure.DI` Compile-Time Composition Root (`DI.Setup`)

- **Apply Only When**: Deploying ultra-low-latency, cold-start-critical, or strictly Native AOT microservices/CLI tools where compile-time verification of missing bindings, cycles, and captive lifetimes justifies stepping outside standard `IServiceCollection` ergonomics.
- **Do NOT Apply When**: Integrating heavily with third-party ASP.NET Core libraries expecting dynamic container scanning, open-generic overrides, or rapid team onboarding on default Microsoft DI.
- **Why Conditional**: `Pure.DI` (MIT) emits plain `new` constructor calls with zero reflection and exposes only declared `Root<T>()` types through `IServiceProvider`, but carries a steeper learning curve and friction with dynamic ecosystems (`INV-007/01` P09).

```csharp
internal partial class AppComposition : ServiceProviderFactory<AppComposition>
{
    [Conditional("DI")]
    private void Setup() => DI.Setup()
        .Root<Owned<WebApplication>>(nameof(Root))
        .Bind().As(Singleton).To<SystemClock>()
        .Bind().To<OrderService>();
}
```

## 4. Non-Best-Practices & Anti-Patterns ([-])

### AP-01: Misordered Security Middleware & `KnownNetworks` (`ASPDEPR005`)

- **What It Looks Like**: Placing `UseCors`, `UseAuthentication`, `UseAuthorization`, `UseRateLimiter`, or `UseOutputCache` before `UseRouting`, placing `UseOutputCache` before `UseCors`, calling deprecated `options.KnownNetworks`, or clearing `KnownIPNetworks`/`KnownProxies` without re-adding exact proxy CIDRs.
- **Why It Is a Bad Practice**: Violates Security and Correctness. Middleware before `UseRouting` cannot see endpoint policies (`[Authorize]`, `[AllowAnonymous]`, `[EnableRateLimiting]`); caching before CORS drops CORS headers; clearing proxy trust without allowlisting CIDRs enables trivial `X-Forwarded-For` spoofing, bypassing rate limits and IP allowlists (`INV-003/01`, `INV-004/03` P08). `KnownNetworks` is obsolete (`ASPDEPR005`) in `.NET 10`.
- **Replace With**: Follow the canonical middleware order and configure `options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(...))` with explicit `ForwardLimit` (BP-01).

### AP-02: Captive Scoped Dependencies & Static Mutable Middleware Config

- **What It Looks Like**: Accepting `DbContext` in a convention middleware constructor (singleton lifetime), or storing host configuration in `internal static` properties on middleware classes.
- **Why It Is a Bad Practice**: Violates Correctness & Concurrency. Singleton-captured `DbContext` causes concurrent thread corruption and memory leaks. Static mutable middleware fields (noted in `FastEndpoints` `AntiforgeryMiddleware.cs`, `INV-003/01` P04) bleed configuration across parallel `WebApplicationFactory` hosts in tests.
- **Replace With**: Use factory-activated `IMiddleware` (BP-02) with `IOptions<T>`, or pass scoped dependencies strictly as method parameters of convention middleware `InvokeAsync`.

### AP-03: Sync-over-Async `ReadToEnd()`, `HttpContext` Capture & Unbounded `Task.Run`

- **What It Looks Like**: Calling `new StreamReader(Request.Body).ReadToEnd()`, passing `HttpContext` across parallel `Task.WhenAll` branches or storing it in fields, or spawning `_ = Task.Run(() => dbContext.SaveChangesAsync())` from an HTTP endpoint.
- **Why It Is a Bad Practice**: Violates Performance, Correctness, and Reliability (`AspNetCore.Docs` `MyFirstController.cs`, `FireAndForgetSecondController.cs`, `INV-002/01` P08/P09). Kestrel disallows sync reads (thread-pool starvation); `HttpContext` is not thread-safe and is recycled after response completion; unawaited `Task.Run` loses work on shutdown, swallows exceptions, and hits `ObjectDisposedException` on captured scoped services.
- **Replace With**: Stream asynchronously (`DeserializeAsync` / `PipeReader`), copy scalar values before parallel tasks, and enqueue background work to a bounded `Channel<T>` drained by a `BackgroundService` creating scopes via `IServiceScopeFactory` (BP-06).

### AP-04: Silencing `IL2026`/`IL3050`, Reflection Scanning & Production EF Core AOT

- **What It Looks Like**: Slapping `[UnconditionalSuppressMessage]` on trim/AOT warnings, calling `Scrutor.Scan(...)` / `Carter` / legacy `MediatR` / `Newtonsoft.Json` in Native AOT services, or shipping EF Core under `<PublishAot>true</PublishAot>`.
- **Why It Is a Bad Practice**: Violates Correctness & Native AOT. Suppressing warnings converts compile-time diagnostics into production `MissingMetadataException` / `PlatformNotSupportedException` crashes. `Scrutor.Scan(...)` invokes `assembly.GetTypes()` (`ReflectionExtensions.cs` L226, `INV-005/01` P01). Microsoft explicitly advises against production Native AOT EF Core deployments (`INV-003/03` matrix).
- **Replace With**: Treat `IL2026`/`IL3050`/`IL2070` as CI errors (BP-04), use source-generated `Immediate.Apis`/`Mediator`/`Mapperly` (BP-05), and pair Native AOT APIs with `Dapper.AOT` (or run standard JIT hosting for EF Core-heavy services).

### AP-05: Mutating Response After `HasStarted`, `DisableRequestSizeLimit` & No-TLS Slim Host

- **What It Looks Like**: Writing headers or status codes in post-`next` middleware without checking `context.Response.HasStarted`, applying `[DisableRequestSizeLimit]` on compressed/public endpoints, or exposing `CreateSlimBuilder` directly to the internet assuming HTTPS is configured.
- **Why It Is a Bad Practice**: Violates Correctness and Security. Modifying headers after `HasStarted` throws `InvalidOperationException` and corrupts framing (`middleware/index.md` L124-L129, `INV-003/01` P01). Disabling request size limits defeats zip-bomb protection (BP-03). `CreateSlimBuilder` intentionally omits HTTPS Kestrel configuration (`native-aot.md` L214-L215, `INV-003/03` P01).
- **Replace With**: Guard post-`next` mutations with `if (!context.Response.HasStarted)`, enforce explicit `[RequestSizeLimit]` caps, and terminate TLS at a trusted ingress or explicitly call `builder.WebHost.UseKestrelHttpsConfiguration()`.

## 5. Production Hardening & Review Checklist

- `[ ]` `UseForwardedHeaders()` runs first with `.NET 10` `KnownIPNetworks` (`System.Net.IPNetwork`) restricted to exact proxy CIDRs (zero `ASPDEPR005` warnings).
- `[ ]` Pipeline order strictly matches `UseRouting` -> `UseCors` -> `UseAuthentication` -> `UseAuthorization` -> `UseAntiforgery` -> `UseRateLimiter` -> `UseOutputCache` -> endpoints.
- `[ ]` Custom middleware with scoped dependencies implements `IMiddleware` and reads config via `IOptions<T>` (no static mutable state).
- `[ ]` Post-`next` middleware checks `!context.Response.HasStarted` before mutating status codes or headers.
- `[ ]` `UseRequestDecompression()` keeps Kestrel `MaxRequestBodySize` active and maps `InvalidDataException`/`InvalidOperationException` to HTTP `400`.
- `[ ]` Zero sync-over-async body reads (`ReadToEnd()`), zero `HttpContext` field capture, and zero unbounded `_ = Task.Run(...)` using scoped services.
- `[ ]` Native AOT services verify `dotnet publish` on the target Linux/Windows RID with zero `IL2026`/`IL3050`/`RDG*` warnings and no `[UnconditionalSuppressMessage]` workarounds.
- `[ ]` Every request, response, SSE, and `ProblemDetails` DTO is registered in `JsonSerializerContext`; custom `JsonConverter`s handle `.NET 10` `reader.HasValueSequence`.
- `[ ]` `CreateSlimBuilder` services explicitly configure TLS termination (trusted ingress or `UseKestrelHttpsConfiguration()`).
- `[ ]` `<InvariantGlobalization>true</InvariantGlobalization>` is enabled only after confirming zero locale-sensitive parsing/formatting requirements.

## 6. Source Citations

- Rubric & Stage 4 handoff: [`../methodology.md`](../../methodology.md)
- `INV-002` Official ASP.NET Core `<= .NET 10` APIs: `INV-002/01` (`01-official-aspnetcore-net10-apis-and-best-practices.md`)
- `INV-003` Middleware & Pipelines: `INV-003/01` (`01-middleware-and-aspnet-pipelines.md`)
- `INV-003` Native AOT Ecosystem: `INV-003/03` (`03-native-aot-publish-and-ecosystem-support.md`)
- `INV-004` Reverse Proxies & `ForwardedHeaders`: `INV-004/03` (`03-http-proxies-reverse-proxies-and-load-balancers.md`)
- `INV-005` Design Patterns & SOLID (`Scrutor.Scan`): `INV-005/01` (`01-design-patterns-and-solid-in-aspnetcore.md`)
- `INV-007` Framework Enablers (`Pure.DI`): `INV-007/01` (`01-framework-enablers-and-syntax-simplifiers-catalog.md`)
