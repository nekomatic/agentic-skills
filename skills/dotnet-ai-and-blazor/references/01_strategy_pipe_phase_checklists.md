# Phase Checklists: .NET AI, VectorData, MCP C# SDK & Blazor Web Pipeline

## Contents

- [Phase 1: Frame](#phase-1-frame)
- [Phase 2: Privacy, Auth & Render-Mode Gate](#phase-2-privacy-auth--render-mode-gate)
- [Phase 3: AI / MCP / Blazor Build](#phase-3-ai--mcp--blazor-build)
- [Phase 4: PII, CORS, XSS & Circuit Hardening](#phase-4-pii-cors-xss--circuit-hardening)
- [Phase 5: C# Hygiene + Evals / Tests](#phase-5-c-hygiene--evals--tests)
- [Phase 6: Release](#phase-6-release)

## Phase 1: Frame

- [ ] Target TFM confirmed strictly within `.NET 8.0`, `.NET 9.0`, or `.NET 10.0` (zero post-.NET 10 targets).
- [ ] AI abstraction selected: `Microsoft.Extensions.AI` (default) vs. `Semantic Kernel` vs. raw vendor SDK.
- [ ] MCP transport & session mode selected: `stdio` (local CLI/desktop) vs. Streamable HTTP `Stateless` (default remote) vs. `Stateful` (sampling/elicitation only).
- [ ] Blazor Web App render mode chosen per component: `Static SSR` / Streaming default vs. Interactive Server, WASM, or Auto.

## Phase 2: Privacy, Auth & Render-Mode Gate

- [ ] **GATE-1** approved before connecting external LLM/vector endpoints or selecting `Stateful` MCP / WASM modes.
- [ ] Exact pinned **`modelcontextprotocol/csharp-sdk`** release license checked (active **MIT -> Apache-2.0** code/spec transition; `CC-BY-4.0` docs).
- [ ] Confirmed zero-PII telemetry policy (`EnableSensitiveData = false` in prod) and fixed `ActivitySourceName`.
- [ ] Confirmed Interactive Auto DI parity across both Server and `.Client` hosts, with zero secrets shipped in `.Client`/WASM.
- [ ] Confirmed `UseDistributedCache` (if enabled) uses multi-node TLS+ACL Redis/`HybridCache` with tenant-scoped cache keys.

## Phase 3: AI / MCP / Blazor Build

- [ ] `IChatClient` registered once via `ChatClientBuilder` in exact order: `UseOpenTelemetry` -> `UseDistributedCache` -> `UseFunctionInvocation`.
- [ ] Tool calling uses `AIFunctionFactory.Create` + `GetStreamingResponseAsync` with `CancellationToken`, argument allowlists, and max iteration caps.
- [ ] `VectorStoreCollection<TKey, TRecord>` uses `notnull` keys, `CancellationToken`, and explicit non-null miss wrappers at repository boundaries.
- [ ] Embeddings pass `.Vector` (`ReadOnlyMemory<float>`) / `.Vector.Span` (`TensorPrimitives`) directly without hot-path `.ToArray`.
- [ ] MCP `stdio` server sets `LogToStandardErrorThreshold = LogLevel.Trace` so `stdout` carries strictly JSON-RPC frames.
- [ ] Blazor `.NET 10` pipeline ordering verified: `UseExceptionHandler(..., createScopeForErrors: true)`, `UseHsts`, `UseStatusCodePagesWithReExecute`, `UseHttpsRedirection`, `UseAntiforgery`, `MapStaticAssets`, `MapRazorComponents<App>`.
- [ ] Prerender/reconnect state uses `.NET 10` `[PersistentState]` (or `.NET 8/9` `PersistentComponentState`) for minimal non-secret view state only.
- [ ] `<EditForm>` sets `FormName`, antiforgery protection, `OnValidSubmit`, and maps to immutable domain `sealed record` commands.

## Phase 4: PII, CORS, XSS & Circuit Hardening

- [ ] **GATE-2** approved before exposing write MCP tools, cross-tenant caching, OAuth/CORS configs, or dynamic HTML rendering.
- [ ] Zero `EnableSensitiveData = true`, zero `Guid.NewGuid` `ActivitySource` names, zero undisposed `TracerProvider`, and zero `AddSource("*")` / `AddMeter("*")` wildcards.
- [ ] Remote MCP HTTP enforces `HttpServerSessionMode.Stateless` (or `Stateful` ONLY with sticky affinity, idle TTL, and `WithExposedHeaders("Mcp-Session-Id")`), HTTPS `JwtBearer` (`RequireHttpsMetadata = true`), RFC 8707 `.AddMcp(...)`, `.RequireAuthorization`, and narrow CORS origins/headers.
- [ ] Zero plaintext `http://` JWT `ValidAudience`, zero wildcard `AllowAnyOrigin`, and zero user name/email PII printed to console/stdout.
- [ ] Zero manual singleton `new HttpClient` in MCP servers/tools; all outbound calls use `IHttpClientFactory` (`AddHttpClient`).
- [ ] Zero secrets, tokens, or PII persisted inside `[PersistentState]`, `PersistentComponentState`, or WASM bundles.
- [ ] `[JSInvokable]` inputs validated strictly; zero unsanitized `MarkupString` XSS sinks.
- [ ] `IJSObjectReference` and `DotNetObjectReference<T>` disposed via `IAsyncDisposable` catching strictly `JSDisconnectedException` (never bare `catch (Exception)`).

## Phase 5: C# Hygiene + Evals / Tests

- [ ] Retry counter tracked (max **3** fix cycles before escalating).
- [ ] **C# hygiene gate -- Nullability**: Zero unflagged `null!`, `default!`, or `!.` (no `Model!.Id` --; use non-null `new` form models, `LookupResult<T>`, `Try*`, `required init`, or `[]`).
- [ ] **C# hygiene gate -- Immutability**: AI requests/results, `DocumentChunk` records, MCP payloads, persisted snapshots, and Blazor domain commands are immutable (`sealed record`, `readonly record struct`, `IReadOnlyList<T>`), cleanly separated from Blazor `[Parameter]` / `[SupplyParameterFromForm]` / `<EditForm>` mutable bind models.
- [ ] **C# hygiene gate -- Zero-copy**: Embedding vectors, similarity math, and responses use `ReadOnlyMemory<float>`, `ReadOnlySpan<float>`, `TensorPrimitives`, and `IAsyncEnumerable` streaming over `.ToArray`.
- [ ] **C# hygiene gate -- Accessibility**: Helper services, tool services, repositories, validators, and mappers default to `internal sealed` (`public` strictly documented for routed Razor component classes, DI contracts, and exported SDK types).
- [ ] Zero discarded async return values (e.g., `await GetMovies;` without assignment) and zero unguarded `.Single(...)` calls.
- [ ] AI tool-calling/prompt-injection evals, MCP `stdio`/HTTP smoke tests, and Blazor component/form tests pass.
- [ ] **Slopwatch check**: Zero `[Skip]`/`Ignore`, `#pragma warning disable`, empty `catch {}`, or weakened assertions.

## Phase 6: Release

- [ ] **GATE-3** approved before deploying AI/MCP/Blazor services to production.
- [ ] LLM token/rate budgets, SignalR circuit limits, Redis TLS+ACL, and OTel cardinality/sampling caps verified.
- [ ] Feature flag / rollback container image pinned and tested (cache key prefix versioned).
- [ ] Pass 2 read-only audit handed off to an independent read-only Pass 2 audit independent read-only Pass 2 audit.
