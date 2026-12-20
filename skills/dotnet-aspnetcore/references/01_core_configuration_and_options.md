# 01. Configuration Binding, Options Validation & Keyed DI (.NET 8--10)

Bind strongly typed configuration safely, fail fast on invalid settings at
startup, stay trim/AOT-compatible, and resolve named implementations cleanly via
keyed DI.

## 1. Choosing `IOptions` vs `IOptionsSnapshot` vs `IOptionsMonitor`

| Interface | DI Lifetime | Reloads on File Change? | Safe in Singletons? | Typical Use Case |
| --- | --- | --- | --- | --- |
| `IOptions<T>` | Singleton | No | Yes `[+]` | Static startup settings (connection endpoints, limits) |
| `IOptionsSnapshot<T>` | Scoped | Yes (per request) | **No** `[-]` | Consistent config view for one HTTP request |
| `IOptionsMonitor<T>` | Singleton | Yes (live `CurrentValue` + `OnChange`) | Yes `[+]` | Feature flags, rotation-safe timeouts in background workers |

## 2. Fail-Fast `ValidateOnStart` & Source-Gen `[OptionsValidator]`

With `<EnableConfigurationBindingGenerator>true</EnableConfigurationBindingGenerator>`
(enabled automatically under `<PublishAot>true</PublishAot>`), `BindConfiguration`
emits compile-time interceptors instead of runtime reflection.

Prefer `[OptionsValidator]` source generation over reflection-based
`ValidateDataAnnotations` so Native AOT builds stay zero-warning:

```csharp
using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Options;

builder.Services.AddOptions<UpstreamOptions>()
    .BindConfiguration(UpstreamOptions.SectionName)
    .Validate(
        o => Uri.TryCreate(o.BaseUrl, UriKind.Absolute, out var uri)
            && uri.Scheme == Uri.UriSchemeHttps,
        "Upstream:BaseUrl must be an absolute HTTPS URI.")
    .ValidateOnStart();

builder.Services.AddSingleton<IValidateOptions<UpstreamOptions>, ValidateUpstreamOptions>();

internal sealed class UpstreamOptions
{
    public const string SectionName = "Upstream";

    [Required]
    public required string BaseUrl { get; init; }

    [Range(1, 60)]
    public int TimeoutSeconds { get; init; } = 10;
}

[OptionsValidator]
internal partial class ValidateUpstreamOptions : IValidateOptions<UpstreamOptions>;
```

## 3. Hardening Diff: Reflection Validation vs Source-Gen

```diff
- builder.Services.AddOptions<UpstreamOptions>()
-     .BindConfiguration("Upstream")
-     .ValidateDataAnnotations() // Reflection! Warns/breaks under PublishAot.
-     .ValidateOnStart();
+ builder.Services.AddOptions<UpstreamOptions>()
+     .BindConfiguration(UpstreamOptions.SectionName)
+     .ValidateOnStart();
+ builder.Services.AddSingleton<IValidateOptions<UpstreamOptions>, ValidateUpstreamOptions>();
```

## 4. Keyed Dependency Injection (`.NET 8+`)

Use keyed services when multiple concrete implementations share one interface
(for example, read-replica vs. primary stores, or multiple webhook verifiers):

```csharp
builder.Services.AddKeyedScoped<IOrderReadStore, PrimaryOrderReadStore>("primary");
builder.Services.AddKeyedScoped<IOrderReadStore, ReplicaOrderReadStore>("replica");

internal static async Task<Ok<OrderDto[]>> ListAsync(
    [FromKeyedServices("replica")] IOrderReadStore store,
    CancellationToken ct) =>
    TypedResults.Ok(await store.ListRecentAsync(ct));
```

Note: `ValidateOnBuild = true` verifies non-keyed constructors; add a smoke test
covering every `[FromKeyedServices("...")]` key name so typos fail in CI rather
than at first request.

## 5. Secrets Hygiene

- Never commit secrets, API keys, or signing keys in `appsettings.json`.
- Use `dotnet user-secrets` in local Development, environment variables or a
  managed vault in production, and avoid logging bound options records directly.
- Do not bind `IConfiguration` directly inside hot-path endpoint handlers; bind
  once through `IOptions<T>` / `IOptionsMonitor<T>`.

## Checklist

- `[ ]` Every critical config section calls `.ValidateOnStart()` so misconfiguration fails before listening.
- `[ ]` AOT hosts enable `EnableConfigurationBindingGenerator` and replace `ValidateDataAnnotations` with `[OptionsValidator]`.
- `[ ]` Options types are `internal sealed` with `required init` properties and bounded `[Range]` rules.
- `[ ]` `[FromKeyedServices("...")]` keys match DI registration constants and are covered by smoke tests.
- `[ ]` Zero secrets stored in committed `appsettings*.json` files.
