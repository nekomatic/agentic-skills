# 03. Interactive Server, WebAssembly & Auto Render Modes

## Contents

- [1. Render-Mode Trade-Off Matrix (`.NET 8--10`)](#1-render-mode-trade-off-matrix-net-8--10)
- [2. Dual-Host DI Contract for Interactive Auto](#2-dual-host-di-contract-for-interactive-auto)
- [3. Circuit & WASM Security Boundaries](#3-circuit--wasm-security-boundaries)
- [4. Checklist](#4-checklist)

Upstream provenance: Section 3.3 (`dotnet/blazor-samples`, MIT code / CC-BY-4.0 docs).

## 1. Render-Mode Trade-Off Matrix (`.NET 8--10`)

| Render Mode | Runs On | Server Memory | Initial Payload | Best Fit |
| --- | --- | --- | --- | --- |
| **Interactive Server** | Server (SignalR circuit) | Higher (per active tab) | Tiny | Internal LOB tools, direct DB/secret access |
| **Interactive WebAssembly** | Browser (`.NET` WASM) | Zero circuit state | Larger (cached after first visit) | Offline-capable or high-user-count public tools |
| **Interactive Auto** | Server first -> WASM later | Drops after first visit | Fast first paint | Public portals wanting instant load + zero steady-state circuit RAM |

## 2. Dual-Host DI Contract for Interactive Auto

Components using `InteractiveAuto` (or `InteractiveWebAssembly`) execute inside **both** the server host (prerendering + initial Server visit) and the browser WASM host (subsequent visits). Define a clean shared interface and register distinct implementations in each host:

```csharp
// Shared contract (can be public inside shared .Contracts assembly)
public interface IOrdersClient
{
    Task<IReadOnlyList<OrderItemDto>> ListAsync(CancellationToken ct);
}

public sealed record OrderItemDto(Guid Id, string Title, decimal Total);

// Server host implementation calls service/DB directly (internal sealed!)
internal sealed class ServerOrdersClient(IOrderQuery query) : IOrdersClient
{
    public Task<IReadOnlyList<OrderItemDto>> ListAsync(CancellationToken ct) =>
        query.ListAsync(ct);
}

// WASM .Client host implementation calls authenticated HTTP API (internal sealed!)
internal sealed class HttpOrdersClient(HttpClient http) : IOrdersClient
{
    public async Task<IReadOnlyList<OrderItemDto>> ListAsync(CancellationToken ct) =>
        await http.GetFromJsonAsync<IReadOnlyList<OrderItemDto>>("/api/orders", ct) ?? [];
}
```

## 3. Circuit & WASM Security Boundaries

- **Zero secrets in `.Client` / WASM**: browser downloads every `.dll` and config file in `wwwroot/`. Keep API keys, connection strings, and signing secrets strictly server-side behind BFF endpoints.
- **Bound Interactive Server circuits**: configure `MaximumDisconnectedCircuitRetention` and max concurrent circuits to prevent memory exhaustion during traffic spikes.
- Always treat `HttpClient` calls from `.Client` as untrusted external calls protected by backend authorization!

## 4. Checklist

- `[+]` Share one `I*Client` contract implemented cleanly on both Server and `.Client` hosts for Auto/WASM.
- `[+]` Keep **zero** secrets or internal EF/SQL types inside `.Client` assemblies.
- `[+]` Tune SignalR circuit retention limits for Interactive Server deployments.
