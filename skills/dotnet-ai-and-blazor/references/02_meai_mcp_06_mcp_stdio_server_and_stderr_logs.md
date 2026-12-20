# 06. MCP C# SDK `stdio` Server & `stderr`-Only Logging

## Contents

- [1. License Transition Notice (`MIT -> Apache-2.0`)](#1-license-transition-notice-mit---apache-20)
- [2. Canonical `stdio` Host (`LogToStandardErrorThreshold`)](#2-canonical-stdio-host-logtostandarderrorthreshold)
- [3. Defining `[McpServerTool]` With `IHttpClientFactory`](#3-defining-mcpservertool-with-ihttpclientfactory)
- [4. Checklist](#4-checklist)

Upstream provenance: `modelcontextprotocol/csharp-sdk` (`main @ 09dafc9`, **MIT -> Apache-2.0** code/spec transition, `CC-BY-4.0` docs) `samples/QuickstartWeatherServer/Program.cs` (L9--L20);,.

## 1. License Transition Notice (`MIT -> Apache-2.0`)

`modelcontextprotocol/csharp-sdk` carries an active **MIT -> Apache-2.0** transition notice on code/spec (`CC-BY-4.0` documentation). Always verify the exact license header on the NuGet version you pin, and preserve required `NOTICE` / attribution files.

## 2. Canonical `stdio` Host (`LogToStandardErrorThreshold`)

Over `stdio` transport, **`stdout` carries JSON-RPC protocol frames exclusively**. A single stray `Console.WriteLine` or default console log corrupts the transport and disconnects the MCP host! Set `LogToStandardErrorThreshold = LogLevel.Trace` so **every** log level routes strictly to `stderr`.

```csharp
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;

var builder = Host.CreateApplicationBuilder(args);

builder.Logging.AddConsole(options =>
{
    options.LogToStandardErrorThreshold = LogLevel.Trace;
});

builder.Services.AddHttpClient("weather-api", client =>
{
    client.BaseAddress = new Uri("https://api.weather.example/");
    client.Timeout = TimeSpan.FromSeconds(10);
});

builder.Services
    .AddMcpServer()
    .WithStdioServerTransport()
    .WithToolsFromAssembly();

await builder.Build().RunAsync();
```

## 3. Defining `[McpServerTool]` With `IHttpClientFactory`

Unlike `QuickstartWeatherServer/Program.cs` L18-L20 ( singleton `new HttpClient`), inject `IHttpClientFactory` and pass `CancellationToken` into every tool call:

```csharp
using System.ComponentModel;
using ModelContextProtocol.Server;

[McpServerToolType]
internal sealed class WeatherTools(IHttpClientFactory httpFactory)
{
    [McpServerTool, Description("Fetch a short weather forecast by region code.")]
    internal async Task<string> GetForecastAsync(
        [Description("Approved 2-letter region code.")] string regionCode,
        CancellationToken ct)
    {
        if (regionCode.Length != 2)
            return "Invalid region code.";

        using var client = httpFactory.CreateClient("weather-api");
        using var response = await client.GetAsync($"forecast/{Uri.EscapeDataString(regionCode)}", ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(ct);
    }
}
```

## 4. Checklist

- `[+]` Route 100% of logging to `stderr` (`LogToStandardErrorThreshold = LogLevel.Trace`); zero `Console.WriteLine`.
- `[+]` Inject `IHttpClientFactory` (never `using var http = new HttpClient` singleton).
- `[+]` Validate and escape every tool parameter (`Uri.EscapeDataString`, length/allowlist caps).
- `[+]` Check the pinned `modelcontextprotocol/csharp-sdk` license notice (`MIT` vs `Apache-2.0`).
