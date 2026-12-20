# 01. `Microsoft.Extensions.AI` Middleware Order & Tool Calling (.NET 8--10)

## Contents

- [AI Abstraction Selector](#ai-abstraction-selector)
- [`ChatClientBuilder` Middleware Order Rule](#chatclientbuilder-middleware-order-rule)
- [Safe `AIFunctionFactory.Create` Tool Calling & Streaming](#safe-aifunctionfactorycreate-tool-calling--streaming)
- [Tenant-Scoped Caching (`UseDistributedCache`)](#tenant-scoped-caching-usedistributedcache)
- [Verification Checklist](#verification-checklist)

## AI Abstraction Selector

| Option | Vendor Lock-In | Middleware / DI | Best Fit |
| --- | --- | --- | --- |
| **`Microsoft.Extensions.AI`** | `[+]` Very low | `[+]` `ChatClientBuilder` decorators | **Default** for C# apps calling OpenAI, Azure OpenAI, Ollama, Anthropic |
| `Semantic Kernel` | `[ ]` Moderate | `[+]` Plugins & filters (builds on MEAI) | Complex multi-agent orchestration / legacy SK prompts |
| Raw Vendor SDK | `[-]` High | `[-]` DIY telemetry/cache/tool loop | Brand-new provider-only APIs not yet in MEAI |

## `ChatClientBuilder` Middleware Order Rule

Attributed to `dotnet/ai-samples @ b4933e6` (`DependencyInjection.cs` L9-L19,
`Middleware.cs` L35-L48):

Decorators wrap outward-in. Place **`UseOpenTelemetry` outermost**, then
**`UseDistributedCache`**, then **`UseFunctionInvocation` innermost** (fixing
`Middleware.cs` L35-L48 where `UseFunctionInvocation` sat outside telemetry!):

```csharp
internal static class AiClientSetup
{
    internal const string ActivitySourceName = "MyApp.AI";

    internal static IServiceCollection AddConfiguredChatClient(
        this IServiceCollection services, IChatClient innerClient)
    {
        services.AddChatClient(innerClient)
            .UseOpenTelemetry(sourceName: ActivitySourceName, configure: o =>
            {
                o.EnableSensitiveData = false; // Zero prompts/PII in prod traces!
            })
            .UseDistributedCache()
            .UseFunctionInvocation();
        return services;
    }
}
```

## Safe `AIFunctionFactory.Create` Tool Calling & Streaming

Attributed to `ToolCalling.cs` (L11-L24):

- Stream responses via `GetStreamingResponseAsync(..., options, ct)` with
 `CancellationToken` propagated end-to-end.
- **Security**: Treat every tool invocation argument as untrusted model output
 -- validate bounds/allowlists/tenant authZ inside every C# tool function, and
 cap maximum tool-call loop iterations to prevent runaway API spend.

## Tenant-Scoped Caching (`UseDistributedCache`)

Attributed to `Caching.cs` (L11-L26):

- Replace `MemoryDistributedCache` demos with TLS+ACL Redis (`IDistributedCache`
 / `HybridCache`) in multi-node deployments.
- Scope cache keys per tenant/user role so one tenant never receives another
 tenant's cached completion.

## Verification Checklist

- `[ ]` `UseOpenTelemetry` wraps outermost; `UseFunctionInvocation` sits innermost.
- `[ ]` `EnableSensitiveData = false` in all non-local environments.
- `[ ]` Every tool validates untrusted LLM arguments and bounds loop iterations.
- `[ ]` Distributed AI cache keys are tenant-scoped with bounded TTLs.
