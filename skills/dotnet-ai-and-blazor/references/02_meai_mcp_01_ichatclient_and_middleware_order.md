# 01. `IChatClient` & `ChatClientBuilder` Middleware Ordering

## Contents

- [1. Why Middleware Order Matters](#1-why-middleware-order-matters)
- [2. Canonical DI Registration](#2-canonical-di-registration)
- [3. Sending Non-Streaming & Streaming Requests](#3-sending-non-streaming--streaming-requests)
- [4. Checklist](#4-checklist)

Upstream provenance: `dotnet/ai-samples` (`main @ b4933e6`, MIT) `DependencyInjection.cs` (L9--L19), `Middleware.cs` (L35--L48);,.

## 1. Why Middleware Order Matters

`ChatClientBuilder` wraps decorators from **outermost (first registered)** to **innermost (closest to the provider)**:

1. **`UseOpenTelemetry` (outermost)**: measures full end-to-end latency including cache hits and multi-turn tool calls.
2. **`UseDistributedCache` (middle)**: short-circuits identical deterministic prompts *before* executing tool calls or LLM inference.
3. **`UseFunctionInvocation` (innermost)**: runs tool-call loops against the underlying provider client.

> Placing `UseFunctionInvocation` outside `UseOpenTelemetry` blinds outer trace spans and breaks cache consistency.

## 2. Canonical DI Registration

```csharp
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

internal static class AiChatRegistration
{
    internal const string ActivitySourceName = "App.AI.Chat";

    internal static IServiceCollection AddAppChatClient(
        this IServiceCollection services,
        IChatClient innerProviderClient)
    {
        services.AddChatClient(innerProviderClient)
            .UseOpenTelemetry(sourceName: ActivitySourceName, configure: static o =>
            {
                o.EnableSensitiveData = false; // Zero prompts/PII in traces
            })
            .UseDistributedCache()
            .UseFunctionInvocation();

        return services;
    }
}
```

## 3. Sending Non-Streaming & Streaming Requests

Always pass explicit `ChatMessage` lists (never leave dead unused conversation lists as in `Middleware.cs` ) and thread `CancellationToken` end-to-end:

```csharp
internal sealed class SummaryService(IChatClient chatClient)
{
    internal async Task<string> SummarizeAsync(string document, CancellationToken ct)
    {
        IReadOnlyList<ChatMessage> messages =
        [
            new(ChatRole.System, "Summarize concisely in three bullet points."),
            new(ChatRole.User, document)
        ];

        ChatResponse response = await chatClient.GetResponseAsync(messages, cancellationToken: ct);
        return response.Text;
    }
}
```

## 4. Checklist

- `[+]` Register `UseOpenTelemetry` -> `UseDistributedCache` -> `UseFunctionInvocation` in exact outer-to-inner order.
- `[+]` Set `EnableSensitiveData = false` in production environments.
- `[+]` Keep `IChatClient` provider-agnostic so OpenAI, Azure OpenAI, Ollama, or fakes swap cleanly in DI/tests.
- `[+]` Thread `CancellationToken` into every `GetResponseAsync` and `GetStreamingResponseAsync` call.
