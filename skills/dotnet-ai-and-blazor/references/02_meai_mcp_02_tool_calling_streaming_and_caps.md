# 02. Tool Calling (`AIFunctionFactory.Create`), Streaming & Iteration Caps

## Contents

- [1. Declaring Safe Strongly Typed AI Tools](#1-declaring-safe-strongly-typed-ai-tools)
- [2. Streaming Responses with `GetStreamingResponseAsync`](#2-streaming-responses-with-getstreamingresponseasync)
- [3. Bounding Tool-Call Iterations & Validating Arguments](#3-bounding-tool-call-iterations--validating-arguments)
- [4. Checklist](#4-checklist)

Upstream provenance: `dotnet/ai-samples` (`main @ b4933e6`, MIT) `ToolCalling.cs` (L11--L24);.

## 1. Declaring Safe Strongly Typed AI Tools

`AIFunctionFactory.Create` generates JSON schemas from C# method signatures and `[Description]` attributes. Treat every tool argument emitted by a model as **untrusted external input** -- enforce allowlists, bounds, and authorization inside the tool body.

```csharp
using System.ComponentModel;
using Microsoft.Extensions.AI;

internal sealed record WeatherSnapshot(string City, double Celsius, string Condition);

internal sealed class WeatherToolSet
{
    private static readonly string[] AllowedCities = ["Seattle", "London", "Tokyo"];

    [Description("Gets the current weather snapshot for an approved city.")]
    internal Task<WeatherSnapshot> GetWeatherAsync(
        [Description("Approved city name.")] string city,
        CancellationToken ct)
    {
        if (!AllowedCities.Contains(city, StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException("City is not in the approved lookup list.");

        ct.ThrowIfCancellationRequested();
        return Task.FromResult(new WeatherSnapshot(city, 14.5, "Cloudy"));
    }

    internal IReadOnlyList<AITool> BuildTools() =>
        [AIFunctionFactory.Create(GetWeatherAsync)];
}
```

## 2. Streaming Responses with `GetStreamingResponseAsync`

```csharp
internal sealed class StreamingAssistant(IChatClient chatClient, WeatherToolSet tools)
{
    internal async IAsyncEnumerable<string> AskStreamAsync(
        string prompt,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        var options = new ChatOptions { Tools = [.. tools.BuildTools()] };
        IReadOnlyList<ChatMessage> messages = [new(ChatRole.User, prompt)];

        await foreach (var update in chatClient.GetStreamingResponseAsync(messages, options, ct))
        {
            if (update.Text.Length > 0)
                yield return update.Text;
        }
    }
}
```

## 3. Bounding Tool-Call Iterations & Validating Arguments

Unconstrained tool loops can spiral into runaway token bills or repeated mutations when models hallucinate retries:

- Cap **`MaximumIterationsPerRequest`** (e.g., `5`) on `FunctionInvokingChatClient` inside `UseFunctionInvocation(configure: c => c.MaximumIterationsPerRequest = 5)`.
- Restrict mutating/destructive tools behind explicit human-in-the-loop confirmation or scoped OAuth claims.
- Propagate `CancellationToken` plus an overall request timeout (`TimeProvider` / linked CTS) to abort stalled provider calls.

## 4. Checklist

- `[+]` Treat all LLM-supplied tool arguments as untrusted input (validate bounds, allowlists, authZ).
- `[+]` Cap `MaximumIterationsPerRequest` inside `UseFunctionInvocation`.
- `[+]` Stream partial tokens via `GetStreamingResponseAsync` with `[EnumeratorCancellation] CancellationToken`.
- `[-]` Never expose arbitrary SQL execution, raw shell commands, or unrestricted filesystem paths as AI tools.
