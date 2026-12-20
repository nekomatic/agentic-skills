# ADR-NNN: .NET AI, MCP C# SDK & Blazor Web App

- **Status**: Proposed (awaiting user sign-off)
- **Target Framework**: `.NET 8` | `.NET 9` | `.NET 10`
- **Scope**: `Microsoft.Extensions.AI` / `VectorData` | MCP C# SDK | Blazor Web App

## Context & Decision Drivers

- LLM provider(s) & portability needs: `<fill>`
- MCP transport (`stdio` vs stateless/stateful Streamable HTTP): `<fill>`
- Blazor render mode(s) per route: `<fill>`
- Data classification / PII rules for prompts, embeddings & browser state: `<fill>`

## Considered Options

1. `<AI: Microsoft.Extensions.AI vs Semantic Kernel vs Raw SDK>`
2. `<MCP: stdio vs Streamable HTTP (stateless / stateful) + RFC 8707>`
3. `<Blazor: Static SSR / Streaming / Interactive Server / WASM / Auto>`

## Decision & Trade-Offs

- **Chosen Stack**: `<options>`
- **Why Not Alternatives**: `<1-2 concise sentences>`
- **Accepted Downsides**: `<trade-off>`

## Requirements (EARS + RFC 2119)

- **REQ-01 (Ubiquitous)**: Production `Microsoft.Extensions.AI` pipelines MUST set `EnableSensitiveData = false` and avoid wildcard `AddSource("*")` / `AddMeter("*")`.
- **REQ-02 (Unwanted Behavior)**: IF an MCP server uses `stdio` transport, THEN application logging MUST write strictly to stderr (zero `Console.Write` stdout framing corruption).
- **REQ-03 (Where)**: WHERE an MCP server exposes remote Streamable HTTP, endpoints MUST enforce HTTPS, `RFC 8707` audience validation, OAuth2 scopes, and `IHttpClientFactory`.
- **REQ-04 (Ubiquitous)**: Blazor `[PersistentState]` and WASM payloads MUST contain zero secrets, and untrusted user/LLM text MUST NEVER render via raw `MarkupString`.
- **REQ-05 (Event-Driven)**: WHEN disposing JS interop references on disconnected Server circuits, `DisposeAsync` MUST catch `JSDisconnectedException` specifically (never blank `catch (Exception)`).
- **REQ-06 (Ubiquitous)**: Non-component services and adapters MUST be `internal sealed`, DTOs immutable (except `[Parameter]`/`[SupplyParameterFromForm]` models), and code free of `Model!.`/`null!`/`!.`.

## Sign-Off Gate

- [ ] User confirmed AI abstraction, middleware ordering, and PII/redaction rules.
- [ ] User confirmed MCP transport, stderr logging, and `RFC 8707` auth boundary.
- [ ] User confirmed Blazor render modes, non-secret `[PersistentState]`, and XSS controls.
- [ ] Ready to hand off (`dotnet-ai-and-blazor-web` / `ai and Blazor workflow steps`).
