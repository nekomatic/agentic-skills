# .NET AI, MCP C# SDK & Blazor Web App Question Tree (.NET <= 10)

Use during the hard intake gate before scaffolding LLM pipelines, vector
stores, MCP servers/clients, or Blazor Web App components.

## Contents

- [1. .NET AI Stack Selection Matrix](#1-net-ai-stack-selection-matrix)
- [2. MCP C# SDK Transport & Auth Matrix](#2-mcp-c-sdk-transport--auth-matrix)
- [3. Blazor Web App Render Mode Matrix (.NET 8/9/10)](#3-blazor-web-app-render-mode-matrix-net-8910)
- [4. C# Hygiene Intake Probes](#4-c-hygiene-intake-probes)
- [5. Mandatory Red-Flag Rejections](#5-mandatory-red-flag-rejections)

## 1. .NET AI Stack Selection Matrix

| Stack | Apply When | Do NOT Apply When | Key Watch-Out |
| --- | --- | --- | --- |
| `Microsoft.Extensions.AI` (`IChatClient`, `IEmbeddingGenerator`) | Default provider-agnostic chat, embeddings, tool calling, middleware, caching | Vendor-exclusive proprietary endpoints with zero portability need | Keep `EnableSensitiveData = false` in prod; order `UseFunctionInvocation` deliberately |
| `Semantic Kernel` | Existing SK plugin ecosystem or multi-agent prompt/planner graphs | Simple request/response chat or embedding calls | Heavier abstraction surface; evaluate AOT/trimming before committing |
| Raw Provider SDK | Bleeding-edge provider-specific APIs not yet abstracted by M.E.AI | Multi-provider switching or shared middleware needs | Wrap behind an `internal sealed` adapter returning immutable domain records |
| `Microsoft.Extensions.VectorData` | Typed vector collection CRUD & similarity search | Tiny fixed FAQ sets (simple keyword search suffices) | Store `ReadOnlyMemory<float>` embeddings; redact PII before indexing |

## 2. MCP C# SDK Transport & Auth Matrix

| Mode | Apply When | Auth & Isolation Rule | Critical Pitfall |
| --- | --- | --- | --- |
| `stdio` | Local trusted desktop/IDE subprocess | OS process/user boundary | **ZERO `Console.Write` / stdout logs** (corrupts JSON-RPC framing; log strictly to stderr!) |
| Streamable HTTP (Stateless) | Horizontally scaled remote tool servers behind LB | HTTPS + `RFC 8707` resource/audience validation + OAuth2 scopes | Plaintext `http://` audience or anonymous remote tool execution |
| Streamable HTTP (Stateful) | Multi-turn remote sessions needing resumability | Sticky routing or shared session store + HTTPS + `RFC 8707` | Memory leaks from unclosed sessions without idle timeouts |

- Always resolve outbound HTTP calls inside MCP tools via `IHttpClientFactory`
 (never singleton `new HttpClient`), enforce strict tool-argument schemas,
 and bound timeout + max payload size per tool call.

## 3. Blazor Web App Render Mode Matrix (.NET 8/9/10)

| Render Mode | Apply When | Do NOT Apply When | State / Security Rule |
| --- | --- | --- | --- |
| Static SSR | Public marketing, docs, standard HTTP POST forms, SEO | Rich client-side drag/drop or live sub-second state | Use `EditForm` + antiforgery + server-side validation |
| Streaming Rendering | Slow DB/API initial reads needing instant skeleton HTML | Interactive mutations mid-stream | Guard null/empty data cleanly without `!.` |
| Interactive Server | Internal dashboards needing tiny download & server secrets | Flaky high-latency mobile networks or huge anonymous concurrency | Cap circuit limits; catch `JSDisconnectedException` on `DisposeAsync` |
| Interactive WebAssembly | Offline-capable or high-CPU client interactions | Holding ANY secret, API key, or direct DB credential | Everything in WASM is user-inspectable! |
| Interactive Auto | Fast initial Server load transitioning to WASM on repeat visits | Simple static pages (unnecessary dual-host complexity) | Persist **non-secret** DTOs only via `[PersistentState]` / `PersistentComponentState` |

## 4. C# Hygiene Intake Probes

1. **Non-Null (`no null!/!.`)**: Ban `Model!.Id`, `= null!;`, and discarded
 calls returning `null`; guard form models cleanly with `required init`,
 `Option`/`Result`, or explicit validation before submission.
2. **Immutability + Blazor Exceptions**: Keep DTOs, chat messages, tool args,
 and state snapshots as `sealed record` / `readonly record struct` +
 `IReadOnlyList<T>`. Confine mutability explicitly to Blazor
 `[Parameter]` / `[SupplyParameterFromForm]` / `EditForm` bound models.
3. **Zero-Copy**: Pass `ReadOnlyMemory<float>` for embeddings and stream token
 chunks (`IAsyncEnumerable<ChatResponseUpdate>`) instead of buffering whole
 completions.
4. **`internal sealed` by Default**: Keep AI adapters, vector repos, MCP tool
 handlers, and state helpers `internal sealed`; reserve `public` for Razor
 components and intentionally exported contracts.

## 5. Mandatory Red-Flag Rejections

- `[-]` `EnableSensitiveData = true` or wildcard `AddSource("*")` / `AddMeter("*")` in production OTel.
- `[-]` `Console.Write` / stdout logging inside MCP `stdio` servers.
- `[-]` Plaintext `http://` audience or unauthenticated remote Streamable HTTP MCP endpoints.
- `[-]` Storing secrets, bearer tokens, or private fields inside `[PersistentState]` or Interactive WASM.
- `[-]` Rendering untrusted user/LLM strings through `MarkupString` (direct XSS!).
- `[-]` Swallowing arbitrary `catch (Exception)` inside `IAsyncDisposable.DisposeAsync` instead of catching `JSDisconnectedException`.
- `[-]` `new HttpClient` per tool call or unguarded `Model!.Id` in `.razor` components.
