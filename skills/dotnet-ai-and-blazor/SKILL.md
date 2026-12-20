---
name: dotnet-ai-and-blazor
description: >-
  Build and configure .NET 8-10 AI/LLM pipelines, Model Context Protocol (MCP) C#
  SDK servers/clients, Blazor Web Apps, Blazorise UI, Orchard Core CMS modules,
  and feature flags (Microsoft.FeatureManagement and OpenFeature). USE FOR:
  IChatClient middleware ordering, bounded tool calling, VectorData embeddings,
  MCP stdio/Streamable HTTP auth, Blazor SSR/StreamRendering/InteractiveAuto,
  PersistentState, EditForm antiforgery, JS interop disposal, and flag filters.
  DO NOT USE FOR: static security gate scanning, non-Blazor REST API design, or
  .NET 11+ previews.
license: MIT
compatibility: ".NET 8, .NET 9, .NET 10 (C# 12-14); static guidance and reference skeletons"
metadata:
  style: tech
---

# .NET AI, MCP SDK, Blazor Web & Feature Flags

This skill carries the `.NET 8--10` knowledge for `Microsoft.Extensions.AI` (`MEAI`),
`Microsoft.Extensions.VectorData`, the official `ModelContextProtocol` C# SDK,
Blazor Web App render modes and forms, Blazorise component libraries, Orchard Core
CMS module authoring, `Microsoft.FeatureManagement`, and OpenFeature providers.

## How to use this skill

1. Confirm target TFM (`net8.0`, `net9.0`, or `net10.0`), AI transport (`stdio` vs
   Streamable HTTP), Blazor render mode (`Static SSR`, `StreamRendering`, `Server`,
   `WebAssembly`, or `Auto`), and flag backend. Read **Target baseline and security
   boundary** and **mental model** below first.
2. Select the single most specific reference file from the **Capability index** and
   read it before editing `.cs` or `.razor` files.
3. Open the matching folder under `examples/` for end-to-end `IChatClient`/MCP wiring,
   Blazor SSR + Interactive forms, and OpenFeature endpoint filter shapes.
4. Before finishing any AI, MCP, Blazor, or feature-flag task, walk the **Pre-flight
   checklist**.

Do not invent MCP attribute names, Blazor middleware orders, or OpenFeature evaluation
APIs. Verify `ModelContextProtocol` package licensing (note the MIT to Apache-2.0
transition notice on upstream C# SDK releases) when pinning dependencies.

## Target baseline and security boundary

- Target `.NET 8`, `.NET 9`, and `.NET 10` (`C# 12--14`) exclusively; exclude `.NET 11+`.
- Default internal helper services to `internal sealed` (`public` only where Razor
  components, CMS modules, or exported APIs require it); use immutable non-form DTOs,
  explicit `CancellationToken`, and zero `null!`/`default!`/`!.`.
- Never log raw prompts, completions, tokens, or PII in telemetry (`EnableSensitiveData
  = false` in production) and never use wildcard `AddSource("*")` / `AddMeter("*")`.
- Treat all LLM outputs, MCP tool arguments, JS interop payloads, and CMS user content
  as untrusted inputs: validate schemas, authorize server-side, and keep Razor HTML
  encoding intact (avoid raw `MarkupString` unless strictly sanitized via allowlist).
- Bundled examples are static reference skeletons only; do not claim compilation or
  runtime execution without building and running a real host project.

## Mental model -- five invariants you must hold

1. **Order `ChatClientBuilder` middleware deliberately.** Wrap `UseOpenTelemetry`
   outside `UseDistributedCache`, and place `UseFunctionInvocation` inside with an
   explicit iteration cap so cache hits, tool spans, and loop limits behave cleanly.
2. **Keep MCP `stdio` stdout strictly for JSON-RPC framing.** A single stray
   `Console.WriteLine` breaks MCP clients. Force `LogToStandardErrorThreshold =
   LogLevel.Trace` on console logging. On Streamable HTTP, require HTTPS JWT
   authorization (`RequireAuthorization`), canonical HTTPS audiences, and narrow CORS.
3. **Blazor render modes define where secrets may live.** Anything serialized via
   `[PersistentState]` / `PersistentComponentState` or shipped to `.Client` WASM is
   public to the browser. Keep API keys, tokens, and PII strictly on the server BFF.
4. **Initialize form models and dispose JS interop handles cleanly.** Avoid nullable
   `Model!.Id` hacks in `EditForm`; bind a non-null private model with `FormName`,
   `OnValidSubmit`, and antiforgery. Always release `IJSObjectReference` and
   `DotNetObjectReference` in `IAsyncDisposable.DisposeAsync`, catching only
   `JSDisconnectedException`.
5. **Feature flags fail closed and decouple evaluation from vendor SDKs.** Evaluate
   targeting/rollout flags with default-off fallbacks and clean context keys; prefer
   OpenFeature when switching or combining providers across services.

## Capability index

### Strategy, Architecture, Style & Playbooks
- [01_strategy_arch_question_tree.md](references/01_strategy_arch_question_tree.md): Decision tree selecting AI middleware, MCP transport, and Blazor render modes.
- [01_strategy_pipe_phase_checklists.md](references/01_strategy_pipe_phase_checklists.md): Phased delivery and hardening checklists for AI, MCP, and Blazor features.
- [01_strategy_style_style_rules.md](references/01_strategy_style_style_rules.md): RFC 2119 style rules for MEAI, MCP, Blazor forms, and hygiene defaults.
- [01_strategy_know_01_microsoft_extensions_ai_middleware_and_tools.md](references/01_strategy_know_01_microsoft_extensions_ai_middleware_and_tools.md): MEAI abstractions, middleware pipeline semantics, and tool-loop safety.
- [01_strategy_know_02_embeddings_vectordata_and_otel_privacy.md](references/01_strategy_know_02_embeddings_vectordata_and_otel_privacy.md): Zero-copy embeddings, VectorData search, and telemetry PII boundaries.
- [01_strategy_know_03_mcp_csharp_sdk_stdio_and_http_auth.md](references/01_strategy_know_03_mcp_csharp_sdk_stdio_and_http_auth.md): MCP stdio framing invariants and RFC 8707 HTTP OAuth resource auth.
- [01_strategy_know_04_blazor_web_render_modes_and_pipeline.md](references/01_strategy_know_04_blazor_web_render_modes_and_pipeline.md): `.NET 8--10` Blazor render-mode trade-offs and middleware order.
- [01_strategy_know_05_blazor_persistent_state_forms_and_antiforgery.md](references/01_strategy_know_05_blazor_persistent_state_forms_and_antiforgery.md): Prerendering state handoff, SSR form binding, and antiforgery.
- [01_strategy_know_06_blazor_circuit_disposal_js_interop_and_security.md](references/01_strategy_know_06_blazor_circuit_disposal_js_interop_and_security.md): Circuit cleanup, `JSDisconnectedException`, and XSS prevention.
- [01_strategy_ref_microsoft_extensions_ai_vectordata_and_mcp_sdk.md](references/01_strategy_ref_microsoft_extensions_ai_vectordata_and_mcp_sdk.md): Compact reference sheet for MEAI, VectorData, and MCP C# SDK.
- [01_strategy_ref_blazor_web_render_modes_state_and_forms.md](references/01_strategy_ref_blazor_web_render_modes_state_and_forms.md): Compact reference sheet for Blazor Web render modes, state, and forms.

### Microsoft.Extensions.AI, VectorData & MCP C# SDK
- [02_meai_mcp_01_ichatclient_and_middleware_order.md](references/02_meai_mcp_01_ichatclient_and_middleware_order.md): `IChatClient` DI setup and canonical `ChatClientBuilder` pipeline ordering.
- [02_meai_mcp_02_tool_calling_streaming_and_caps.md](references/02_meai_mcp_02_tool_calling_streaming_and_caps.md): `AIFunctionFactory` tools, streaming responses, and iteration/budget caps.
- [02_meai_mcp_03_embeddings_and_zero_copy_vectors.md](references/02_meai_mcp_03_embeddings_and_zero_copy_vectors.md): `IEmbeddingGenerator`, `ReadOnlyMemory`, and `TensorPrimitives.CosineSimilarity`.
- [02_meai_mcp_04_vectordata_collections_and_search.md](references/02_meai_mcp_04_vectordata_collections_and_search.md): `VectorStoreCollection` schema attributes, upserts, and filtered similarity search.
- [02_meai_mcp_05_otel_privacy_and_distributed_cache.md](references/02_meai_mcp_05_otel_privacy_and_distributed_cache.md): Constant `ActivitySourceName`, `EnableSensitiveData = false`, and semantic/exact caching.
- [02_meai_mcp_06_mcp_stdio_server_and_stderr_logs.md](references/02_meai_mcp_06_mcp_stdio_server_and_stderr_logs.md): `WithStdioServerTransport`, tool registration, and stderr-only logging.
- [02_meai_mcp_07_mcp_streamable_http_auth_and_cors.md](references/02_meai_mcp_07_mcp_streamable_http_auth_and_cors.md): `MapMcp`, stateless vs stateful sessions, JWT bearer auth, and CORS policies.
- [02_meai_mcp_08_antipatterns_pii_wildcards_and_httpclient.md](references/02_meai_mcp_08_antipatterns_pii_wildcards_and_httpclient.md): PII leaks, wildcard meters, singleton `HttpClient`, and remediation diffs.

### Blazor Web Apps (.NET 8-10)
- [03_blazor_web_01_dotnet10_pipeline_and_static_assets.md](references/03_blazor_web_01_dotnet10_pipeline_and_static_assets.md): Canonical `Program.cs` ordering with `UseAntiforgery` and `MapStaticAssets`.
- [03_blazor_web_02_static_ssr_and_stream_rendering.md](references/03_blazor_web_02_static_ssr_and_stream_rendering.md): Static SSR defaults, `[StreamRendering]`, and enhanced navigation.
- [03_blazor_web_03_interactive_server_wasm_and_auto.md](references/03_blazor_web_03_interactive_server_wasm_and_auto.md): Choosing Interactive Server, WebAssembly, and Auto boundaries cleanly.
- [03_blazor_web_04_persistent_state_and_prerendering.md](references/03_blazor_web_04_persistent_state_and_prerendering.md): `.NET 10` `[PersistentState]` and `.NET 8/9` `PersistentComponentState`.
- [03_blazor_web_05_editform_antiforgery_and_validation.md](references/03_blazor_web_05_editform_antiforgery_and_validation.md): `FormName`, `OnValidSubmit`, `[SupplyParameterFromForm]`, and command mapping.
- [03_blazor_web_06_circuit_disposal_and_js_disconnected.md](references/03_blazor_web_06_circuit_disposal_and_js_disconnected.md): `IAsyncDisposable`, JS module teardown, and catching `JSDisconnectedException`.
- [03_blazor_web_07_js_interop_security_and_no_xss.md](references/03_blazor_web_07_js_interop_security_and_no_xss.md): Safe `[JSInvokable]` validation and avoiding unsanitized `MarkupString`.
- [03_blazor_web_08_antipatterns_starship_and_movieapi_diffs.md](references/03_blazor_web_08_antipatterns_starship_and_movieapi_diffs.md): Discarded async loaders, `.Single` crashes, `Model!.` bugs, and clean diffs.

### Blazorise UI, Orchard Core CMS & Feature Flags
- [04_blazorise_guide.md](references/04_blazorise_guide.md): Blazorise provider setup, DataGrid/form patterns, validation, and licensing notes.
- [04_orchard_cms_guide.md](references/04_orchard_cms_guide.md): Orchard Core CMS modules, `Manifest.cs`, content parts, migrations, and Liquid/Razor shapes.
- [04_feature_mgmt_guide.md](references/04_feature_mgmt_guide.md): `Microsoft.FeatureManagement` filters, targeting, percentage rollouts, and Razor tag/endpoint gates.
- [04_openfeature_guide.md](references/04_openfeature_guide.md): OpenFeature .NET SDK, evaluation contexts, hooks, custom providers, and DI integration.

## Common task playbooks

- **Build an `IChatClient` + MCP stdio tool server**: Read `02_meai_mcp_01_ichatclient_and_middleware_order.md` and `02_meai_mcp_06_mcp_stdio_server_and_stderr_logs.md`, then inspect `examples/meai_mcp_tool_server/`.
- **Create a Blazor SSR + streaming + validated form page**: Read `03_blazor_web_02_static_ssr_and_stream_rendering.md`, `03_blazor_web_04_persistent_state_and_prerendering.md`, and `03_blazor_web_05_editform_antiforgery_and_validation.md`, then inspect `examples/blazor_ssr_interactive_stream/`.
- **Roll out endpoints safely behind OpenFeature flags**: Read `04_openfeature_guide.md` and `04_feature_mgmt_guide.md`, then inspect `examples/openfeature_flag_filter/`.
- **Record AI/MCP/Blazor architectural decisions**: Start with `01_strategy_arch_question_tree.md` and `assets/ai-blazor-decision-record.md`.
- **Add an Orchard Core CMS module**: Read `04_orchard_cms_guide.md` and keep CMS permissions, migrations, and Razor encoding strictly enforced.

## Pre-flight checklist before declaring work done

- [ ] Target TFM is `net8.0`, `net9.0`, or `net10.0` (zero `.NET 11+`).
- [ ] `ChatClientBuilder` orders `UseOpenTelemetry` -> `UseDistributedCache` -> `UseFunctionInvocation` with `EnableSensitiveData = false` and constant `ActivitySourceName`.
- [ ] OpenTelemetry subscribes to explicit named `ActivitySource` and `Meter` names (zero `"*"` wildcards).
- [ ] MCP tools inject `IHttpClientFactory` (zero `new HttpClient()`), validate arguments, and enforce auth/size limits.
- [ ] MCP `stdio` servers configure `LogToStandardErrorThreshold = LogLevel.Trace` and contain zero `Console.Write*` calls.
- [ ] MCP HTTP servers enforce HTTPS JWT audiences, `.RequireAuthorization()`, and narrow CORS origins (zero wildcards).
- [ ] `[PersistentState]` / `PersistentComponentState` and `.Client` WASM carry zero secrets, tokens, or PII.
- [ ] Blazor forms initialize non-null bind models with `FormName`, `OnValidSubmit`, and antiforgery (zero `Model!.` or `null!`).
- [ ] Zero unsanitized `MarkupString` casts; all `[JSInvokable]` parameters are validated server-side.
- [ ] `DisposeAsync` cleans up `IJSObjectReference` / `DotNetObjectReference` and catches `JSDisconnectedException` specifically.

## Conventions used across this skill

- "MEAI" = `Microsoft.Extensions.AI` (`IChatClient`, `IEmbeddingGenerator`, `AIFunctionFactory`).
- "MCP" = Model Context Protocol (official `ModelContextProtocol` C# SDK).
- "SSR" = Static Server-Side Rendering in Blazor Web Apps.
- Examples target `.NET 8--10`, omit `null!`/`default!`/`!.`, and pass explicit `CancellationToken`.

## Where to look inside this skill

- `references/` -- 31 category-prefixed deep dives (`01_strategy_*`, `02_meai_mcp_*`, `03_blazor_web_*`, `04_*`).
- `assets/ai-blazor-decision-record.md` -- ADR template for AI, MCP, and Blazor render-mode decisions.
- `examples/README.md` -- index pairing each original `.NET 8--10` example skeleton with its reference doc.
- `examples/meai_mcp_tool_server/` -- `ChatClientBuilder` middleware pipeline + `stdio` MCP tool server using `IHttpClientFactory`.
- `examples/blazor_ssr_interactive_stream/` -- canonical `.NET 10` Blazor pipeline, `[StreamRendering]` list, and validated `EditForm`.
- `examples/openfeature_flag_filter/` -- OpenFeature DI setup and minimal-API endpoint filter defaulting closed.
