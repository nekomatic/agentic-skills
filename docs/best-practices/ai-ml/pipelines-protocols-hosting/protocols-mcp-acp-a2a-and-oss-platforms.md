# AI Interoperability Protocols (MCP, ACP, A2A) & OSS Platforms

- **Domain**: `ai-ml-and-local-hosting` (Subject D, Doc 2/3 -- **Stage 4 Skills Deferred**: knowledge + examples only)
- **Target Scope**: Cross-stack AI interoperability across **MCP**, **A2A v1.0** (absorbing archived IBM ACP), **Zed/JetBrains ACP**, OpenAI-compatible inference APIs, OpenTelemetry GenAI SemConv, and OSS serving/orchestration platforms (`vLLM`, `Ollama`, `LiteLLM`, `LangGraph`/`ADK`, `MEAI`/`MAF`)
- **Side**: Server / Client / Gateway / Local Daemon
- **Justification Rubric**: [`../methodology.md`](../../methodology.md)
- **Primary Evidence**: `INV-021/02`: INV-021 Slice 2: Protocols (MCP, ACP, A2A) & OSS AI Platforms (`P01`--`P14`)
- **Cross-References**: `INV-015` [`microsoft-extensions-ai-vectordata-and-mcp-sdk.md`](../../dotnet/ai-and-blazor/microsoft-extensions-ai-vectordata-and-mcp-sdk.md); `INV-016` [`multi-agent-orchestration-and-coordination.md`](../../agentic/swarms-and-orchestration/multi-agent-orchestration-and-coordination.md), [`rules-hooks-plugins-and-sandboxing.md`](../../agentic/harness-and-plugins/rules-hooks-plugins-and-sandboxing.md); `INV-020` [`java-and-kotlin-jvm.md`](../../jvm/idioms/java-and-kotlin.md)

---

## 1. Context & When to Apply

Production agentic systems cross four distinct trust and protocol boundaries: tool invocation inside one agent, opaque delegation across organizations, editor-to-agent control in IDEs, and stateless inference calls to model servers. Mixing these layers -- or confusing the two unrelated "ACP" acronyms -- creates brittle integrations and critical SSRF, IDOR, confused-deputy, and prompt-injection vulnerabilities.

Apply this guidance when designing or reviewing:
- Multi-agent ecosystems combining **MCP** (tools/resources/prompts), **A2A v1.0** (peer agents), **Zed/JetBrains ACP** (IDE <-> coding agent), and `/v1/chat/completions` gateways (`vLLM`, `Ollama`, `LiteLLM`).
- Remote Agent Card discovery, OAuth 2.0/2.1 delegation, multi-tenant task APIs, streaming SSE, or webhook callbacks.
- OpenTelemetry GenAI tracing across `.NET <= 10`, JVM, Native, and Python stacks.

**License & Scope Hygiene**: `a2aproject/A2A` (`main @ bdd9c9e`), OpenTelemetry GenAI SemConv, archived IBM ACP, and Zed/JetBrains ACP are **Apache-2.0**. All snippets below are minimal, **original**, license-clean illustrative examples. Subject D remains **deferred** for Stage 4 deliverable skills.

---

## 2. Decision & Justification Matrix ([+] vs. [ ] vs. [-])

| ID | Status | Pattern / Decision | Evidence (`INV-021/02`) | 5-Pillar Rationale Summary |
|---|---|---|---|---|
| `BP-01` | `[+]` | Clean vertical (`MCP`) vs horizontal (`A2A`) vs IDE (`ACP`) vs inference layering | `P06`, `P07` | Treats peer agents as opaque boundaries, protects internal prompts/creds, and preserves vendor/runtime independence. |
| `BP-02` | `[+]` | Single normative contract (`a2a.proto`) with multi-binding SDK equivalence | `P01`, `P07` | Eliminates REST/gRPC/JSON-RPC schema drift across `.NET`, JVM, Go, Rust, and Python SDKs. |
| `BP-03` | `[+]` | JWS-signed Agent Card discovery (`RFC 8785` + `RFC 7515`) with pinned `jku` | `P02` | Blocks agent impersonation and MITM tampering while eliminating blind `jku` SSRF fetches. |
| `BP-04` | `[+]` | Modern OAuth 2.0 (PKCE, Device Code, mTLS) & RFC 8693 Token Exchange | `P03`, `P13` | Removes deprecated implicit/password grants and prevents confused-deputy ambient token replay. |
| `BP-05` | `[+]` | Multi-tenant caller-scoped `ListTasks`, cursor pagination & duration-matched delivery | `P04`, `P05` | Closes cross-tenant IDOR and unbounded list DoS; avoids holding HTTP connections open for multi-minute tasks. |
| `BP-06` | `[+]` | Standardized OpenTelemetry GenAI SemConv (`EnableSensitiveData = false`) | `P08` | Vendor-neutral `agent.run` tracing, token/cost telemetry, and zero prompt/PII leakage in production logs. |
| `CP-01` | `[ ]` | Stateless HTTP vs stateful streaming & durable event replay | `P09` | Stateless scales horizontally without affinity; stateful `SubscribeToTask`/sampling needs durable logs and idle TTLs. |
| `CP-02` | `[ ]` | Protocol disambiguation, version negotiation & OSS platform selection | `P10`, Sec 2.2 | Qualify IBM ACP (-> A2A) vs Zed ACP; use gateway version adapters and match `vLLM`/`Ollama`/`LiteLLM` to deployment tier. |
| `AP-01` | `[-]` | Webhook & `jku` SSRF in `TaskPushNotificationConfig` / Agent Cards | `P11` | Lets untrusted clients probe cloud metadata (`169.254.169.254`), `localhost`, or internal RFC 1918 services. |
| `AP-02` | `[-]` | Indirect prompt injection across peer-agent artifacts & tool outputs | `P12` | Compromised downstream agents or MCP tools can hijack orchestrator tool calls if treated as trusted instructions. |
| `AP-03` | `[-]` | Ambient Bearer token forwarding & unauthenticated `0.0.0.0` local daemons | `P13` | Enables cross-service token replay and exposes local GPU compute and user prompts to the entire LAN. |
| `AP-04` | `[-]` | Targeting archived IBM ACP & leaking logs to `stdio` JSON-RPC `stdout` | `P14` | Builds on a dead-end archived standard and corrupts MCP / Zed ACP JSON-RPC framing immediately. |

---

## 3. Recommended Best Practices ([+]) & Conditional Patterns ([ ])

### `BP-01`: Clean Vertical (`MCP`) vs Horizontal (`A2A`) vs IDE (`ACP`) vs Inference Layering `[+]`
- **Evidence**: `INV-021/02` `P06`, `P07` (`a2aproject/A2A @ bdd9c9e`; `INV-015/05`; `agentclientprotocol.com`).
- **Why Best Practice**:
  1. *Correctness*: Assigns each protocol one non-overlapping job: **MCP** connects an agent vertically to tools/resources/prompts; **A2A v1.0** delegates horizontally between opaque peer agents; **Zed/JetBrains ACP** connects an editor/IDE to a coding agent; **OpenAI-compatible `/v1/chat/completions`** fronts interchangeable inference backends.
  2. *Security*: Treating A2A peers as opaque prevents leaking system prompts, chain-of-thought, or raw tool credentials across organizational boundaries.
  3. *Performance*: Avoids serializing bulky raw tool schemas through multi-agent hops.
  4. *Maintainability*: Teams swap inference engines (`vLLM`, `Ollama`, `LiteLLM`) or agent frameworks (`LangGraph`, `ADK`, `MEAI`/`MAF`) behind standard boundaries.
  5. *Cost/Licensing*: Zero vendor lock-in; all four layers are open `Apache-2.0`/community standards.
- **Why Not Alternatives**: Using one monolithic framework RPC for tools, peers, IDEs, and model serving couples every team to a single SDK and widens credential blast radius.

```text
// Original illustrative architecture: four cleanly separated AI protocol boundaries
[IDE / Editor] <-- Zed/JetBrains ACP (JSON-RPC) --> [Orchestrator Agent]
                                                       |             \
                       MCP (tools/resources) <---------+              +--> A2A v1.0 (opaque peer agent)
                                                       |
                                      /v1/chat/completions (SSE) --> [LiteLLM / vLLM / Ollama]
```

### `BP-02`: Single Normative Contract (`a2a.proto`) With Multi-Binding Equivalence `[+]`
- **Evidence**: `INV-021/02` `P01`, `P07` (`a2aproject/A2A @ bdd9c9e`, `specification/a2a.proto`, `docs/whats-new-v1.md`).
- **Why Best Practice**:
  1. *Correctness*: Generating REST (`google.api.http`), gRPC, and JSON-RPC stubs from one normative `lf.a2a.v1` schema (`csharp_namespace`, `java_package`, `go_package`) keeps wire semantics identical across transports. ProtoJSON member-name discrimination replaces fragile ad-hoc `kind` fields.
  2. *Security*: Strict typed schema validation rejects malformed or extra unexpected fields at ingress.
  3. *Performance*: Native gRPC streaming supports high-throughput binary/multiplexed transport while keeping REST/JSON-RPC available for browser and edge clients.
  4. *Maintainability*: Decouples `.NET <= 10`, Java/Kotlin, Go, Rust, and Python agents from each other's implementation stacks.
  5. *Cost/Licensing*: Prevents multi-language SDK drift bugs (`Apache-2.0`).
- **Why Not Alternatives**: Hand-maintained per-language JSON DTOs silently diverge on enum values, nullability, and streaming event envelopes.

### `BP-03`: JWS-Signed Agent Card Discovery (`RFC 8785` + `RFC 7515`) With Pinned `jku` `[+]`
- **Evidence**: `INV-021/02` `P02` (`a2aproject/A2A @ bdd9c9e`, `specification/a2a.proto`, `docs/specification.md`).
- **Why Best Practice**:
  1. *Correctness*: Verifies canonicalized JSON (`RFC 8785`) signatures carried in `AgentCardSignature` entries at `/.well-known/agent-card.json`.
  2. *Security*: Defends against agent impersonation and MITM capability tampering **only when** callers validate the JWS signature *and* enforce an explicit domain/issuer allowlist on any `jku` JWKS URL (see `AP-01`).
  3. *Performance*: Cache verified keys and Agent Cards respectfully by `Cache-Control` / TTL to avoid repeated JWKS fetches.
  4. *Maintainability*: Uses standard `ES256`/JWS libraries across all languages rather than bespoke signing schemes.
  5. *Cost/Licensing*: Eliminates manual static key-file rotation across trusted partner fleets.
- **Why Not Alternatives**: Trusting unsigned JSON Agent Cards allows DNS/proxy tampering to redirect tool or task traffic to attacker endpoints.

### `BP-04`: Modern OAuth 2.0 (PKCE, Device Code, mTLS) & RFC 8693 Token Exchange `[+]`
- **Evidence**: `INV-021/02` `P03`, `P13` (`a2aproject/A2A @ bdd9c9e`, `docs/whats-new-v1.md`; `INV-015/05`).
- **Why Best Practice**:
  1. *Correctness*: Aligns A2A v1.0 (`pkce_required`, RFC 8628 Device Code, mTLS; implicit/password grants removed) with MCP RFC 8707 protected resource metadata and OAuth 2.1.
  2. *Security*: Down-scoping audience-bound tokens per hop via **RFC 8693 Token Exchange** ensures a compromised downstream agent cannot replay the caller's full-privilege Bearer token against unrelated APIs.
  3. *Performance*: Short-lived cached JWTs validate locally via pinned JWKS with minimal latency.
  4. *Maintainability*: Standardizes Zero-Trust service identity across human-present and headless agent workflows.
  5. *Cost/Licensing*: Reuses enterprise IdP/OIDC infrastructure without bespoke API-key sprawl.
- **Why Not Alternatives**: Forwarding raw ambient Bearer tokens verbatim turns every peer agent into a confused deputy (see `AP-03`).

### `BP-05`: Multi-Tenant Caller-Scoped `ListTasks`, Cursor Pagination & Duration-Matched Delivery `[+]`
- **Evidence**: `INV-021/02` `P04`, `P05` (`a2aproject/A2A @ bdd9c9e`, `specification/a2a.proto`, `docs/specification.md`).
- **Why Best Practice**:
  1. *Correctness*: Plain UUID task IDs scoped under `/{tenant}/...`, returning `UnsupportedOperationError` when subscribing to already-terminal tasks. Matches delivery mode to duration: synchronous `SendMessage` (short), `SendStreamingMessage` / `SubscribeToTask` (interactive), and `TaskPushNotificationConfig` webhooks (multi-minute / human-in-the-loop, at-least-once delivery, `10--30s` timeout).
  2. *Security*: Caller-scoped authorization on `GetTask`/`ListTasks`/`CancelTask` closes cross-tenant IDOR task enumeration.
  3. *Performance*: Mandatory cursor pagination sorted by last update descending bounds memory and DB scans; webhooks free long-lived HTTP/gRPC sockets.
  4. *Maintainability*: Mirrors standard cloud async-job patterns (`Subject G`).
  5. *Cost/Licensing*: Prevents idle socket exhaustion across gateways and proxies.
- **Why Not Alternatives**: Unscoped `ListTasks` leaks tenant metadata; holding streaming connections open for hours breaks load balancers.

### `BP-06`: Standardized OpenTelemetry GenAI Semantic Conventions (`EnableSensitiveData = false`) `[+]`
- **Evidence**: `INV-021/02` `P08` (`INV-015/05` `BP-04`; `INV-020/02` `P03`).
- **Why Best Practice**:
  1. *Correctness*: Emits root `agent.run` spans with child LLM and tool spans carrying standardized `gen_ai.*` attributes (model ID, token counts, finish reason, latency).
  2. *Security*: Keeps **`EnableSensitiveData = false`** in production so raw user prompts, PII, and tool payloads never land in shared telemetry backends. Never register wildcard `AddSource("*")`.
  3. *Performance*: Async batched OTLP export keeps tracing off the critical inference path.
  4. *Maintainability*: One instrumentation pipeline feeds Datadog, Honeycomb, Langfuse, or MLflow without SDK rewrites.
  5. *Cost/Licensing*: Enables per-tenant token and cost attribution (`FinOps`) alongside low-cardinality metric tags (`INV-020/02`).
- **Why Not Alternatives**: Proprietary per-vendor tracing SDKs lock evals and prompt logs inside one SaaS platform.

### `CP-01`: Stateless HTTP vs Stateful Streaming & Durable Event Replay `[ ]`
- **Evidence**: `INV-021/02` `P09` (`a2aproject/A2A`; `INV-015/05` `CP-03`).
- **Apply Only When**: Default to **stateless HTTP** (`MCP` default) for horizontal scaling with zero session affinity. Opt into **stateful streams** (MCP sampling/elicitation or concurrent A2A `SubscribeToTask` streams) only when disconnected resume or server-to-client callbacks are required -- backed by a durable event log, shared pub/sub or sticky routing, and explicit idle TTLs.
- **Do NOT Apply When**: Deploying stateful in-memory stream registries behind round-robin multi-replica load balancers.
- **Why Conditional (5-Pillar Trade-Off)**: Stateless maximizes availability and simplicity; stateful enables richer interactive flows at the cost of distributed state coordination and TTL hygiene.

### `CP-02`: Protocol Disambiguation, Version Negotiation & OSS Platform Choice `[ ]`
- **Evidence**: `INV-021/02` `P10`, Sec 2.2 (`a2aproject/A2A`; IBM ACP archive notice; Zed ACP spec).
- **Apply Only When**:
  - **ACP Disambiguation**: Qualify every ADR/spec as either **IBM ACP (archived -> merged into A2A)** or **Zed/JetBrains ACP (active IDE <-> coding agent)**.
  - **Version Negotiation**: Enforce explicit `A2A-Version` / `A2A-Extensions` floors at gateways so `v0.3 -> v1.0` peers migrate incrementally without simultaneous cutovers.
  - **OSS Serving Tier**: Use `Ollama` for single-user local dev only; `vLLM` (Linux/CUDA PagedAttention) for multi-tenant GPU serving; `LiteLLM` as a secured spend-capped multi-provider proxy; plain code workflows before heavy `LangGraph`/`ADK` graphs (`INV-016`).
- **Do NOT Apply When**: Shipping single-user `Ollama` defaults as multi-tenant production infrastructure, or leaving required extensions silently ignored.
- **Why Conditional (5-Pillar Trade-Off)**: Operational maturity, GPU footprint, and protocol migration timelines vary widely by deployment tier.

---

## 4. Non-Best-Practices & Anti-Patterns ([-])

### `AP-01`: Webhook & `jku` SSRF in `TaskPushNotificationConfig` / Agent Cards `[-]`
- **Evidence**: `INV-021/02` `P11` (`a2aproject/A2A @ bdd9c9e`, `docs/specification.md`).
- **What It Looks Like**: Sending server-initiated `POST {webhook_url}` from untrusted client configs or fetching remote `jku` JWKS URLs from untrusted Agent Cards without outbound validation.
- **Why It Is a Bad Practice**: Enables classic **SSRF** against cloud metadata (`169.254.169.254`), `127.0.0.1`, and internal RFC 1918 networks, including via DNS rebinding.
- **Replace With**: Enforce HTTPS-only, resolve-and-validate IP against private/link-local/loopback denylists (pinning the resolved IP per request), require explicit outbound egress allowlists, authenticate webhooks with HMAC/JWS, and cap timeouts at `10--30s`.

```python
# Original illustrative SSRF guard skeleton before outbound webhook / jku fetch
import ipaddress, socket
from urllib.parse import urlparse

def validate_outbound_https(url: str, allowed_hosts: set[str]) -> str:
    parsed = urlparse(url)
    if parsed.scheme != "https" or not parsed.hostname or parsed.hostname not in allowed_hosts:
        raise ValueError("Blocked non-HTTPS or non-allowlisted outbound host")
    for info in socket.getaddrinfo(parsed.hostname, 443, type=socket.SOCK_STREAM):
        ip = ipaddress.ip_address(info[4][0])
        if ip.is_private or ip.is_loopback or ip.is_link_local or ip.is_reserved:
            raise ValueError(f"Blocked non-public resolved IP: {ip}")
    return url
```

### `AP-02`: Indirect Prompt Injection Across Peer-Agent Artifacts & Tool Outputs `[-]`
- **Evidence**: `INV-021/02` `P12` (`INV-016` `rules-hooks-plugins-and-sandboxing.md`).
- **What It Looks Like**: Concatenating raw A2A `TaskArtifactUpdateEvent` text or MCP tool output directly into privileged orchestrator system prompts without isolation or deterministic tool guards.
- **Why It Is a Bad Practice**: A compromised or malicious peer agent or external web page can steer the orchestrator into exfiltrating secrets or invoking destructive tools.
- **Replace With**: Treat all peer-agent artifacts and MCP outputs strictly as **untrusted data**, enforce deterministic `PreToolUse` / `tripwire_triggered` policy gates outside the model (`INV-016`), and grant minimal per-task OAuth scopes (`BP-04`).

### `AP-03`: Ambient Bearer Token Forwarding & Unauthenticated `0.0.0.0` Local Daemons `[-]`
- **Evidence**: `INV-021/02` `P13` (`INV-015/05`; local `Ollama`/`llama-server` defaults).
- **What It Looks Like**: Passing the end-user's raw Bearer token verbatim to third-party A2A/MCP servers, or binding `Ollama`, `llama-server`, or HTTP MCP servers to `0.0.0.0` without authentication.
- **Why It Is a Bad Practice**: Enables confused-deputy token replay across unrelated services and exposes local GPU compute, model weights, and private prompts to every host on the LAN.
- **Replace With**: Bind local daemons strictly to `127.0.0.1` or Unix Domain Sockets with explicit auth, and exchange tokens via **RFC 8693** with narrowed `aud`/scope per hop (`BP-04`).

### `AP-04`: Building on Archived IBM ACP & Polluting `stdio` JSON-RPC `stdout` `[-]`
- **Evidence**: `INV-021/02` `P14` (`INV-015/05`; archived IBM ACP vs active Zed ACP).
- **What It Looks Like**: Starting new multi-agent integrations on the archived IBM ACP repo, or calling `Console.WriteLine` / `print()` logging inside an MCP or Zed/JetBrains ACP `stdio` server.
- **Why It Is a Bad Practice**: Archived IBM ACP is a dead-end maintenance branch superseded by A2A; writing non-protocol bytes to `stdout` breaks JSON-RPC framing and crashes host IDE/agent clients.
- **Replace With**: Target **A2A v1.0** for peer agents, **MCP** for tools, and **Zed/JetBrains ACP** for IDE <-> coding agent; direct all `stdio` diagnostics strictly to **`stderr`**.

---

## 5. Production Hardening & Review Checklist

- [ ] Architecture cleanly separates **MCP** (agent <-> tools), **A2A v1.0** (agent <-> opaque peer), **Zed/JetBrains ACP** (IDE <-> coding agent), and `/v1/chat/completions` inference (`BP-01`, `CP-02`).
- [ ] All specs disambiguate archived **IBM ACP (-> A2A)** vs active **Zed/JetBrains ACP**, and enforce explicit `A2A-Version` floors (`CP-02`, `AP-04`).
- [ ] A2A multi-binding SDKs generate from one normative `a2a.proto` schema (`BP-02`).
- [ ] Remote Agent Cards verify `AgentCardSignature` (JWS + RFC 8785 canonicalization) **and** pin/allowlist `jku` domains (`BP-03`, `AP-01`).
- [ ] OAuth uses PKCE / Device Code / mTLS (no implicit/password grants) and **RFC 8693 Token Exchange** across hops (zero raw ambient Bearer forwarding) (`BP-04`, `AP-03`).
- [ ] Outbound webhooks and `jku` fetches block private/loopback/link-local/metadata IPs, require HTTPS + egress allowlists, authenticate payloads, and enforce `10--30s` timeouts (`AP-01`).
- [ ] `GetTask`/`ListTasks`/`CancelTask` enforce tenant + caller scoping and cursor pagination (`BP-05`).
- [ ] Peer-agent artifacts and MCP tool responses are treated as untrusted data guarded by deterministic `PreToolUse` / tripwire checks (`AP-02`).
- [ ] Local inference/MCP daemons bind to `127.0.0.1`/UDS with auth, and `stdio` servers log exclusively to `stderr` (`AP-03`, `AP-04`).
- [ ] OpenTelemetry GenAI spans keep `EnableSensitiveData = false` in production with zero wildcard `AddSource("*")` (`BP-06`).

---

## 6. Source Citations

- [`../methodology.md`](../../methodology.md) -- Stage 3 5-Pillar Justification Rubric, classification criteria, and layout.
- `INV-021/02` (`02-protocols-mcp-acp-a2a-and-oss-platforms.md`) -- Attributed patterns `P01`--`P14` (`a2aproject/A2A @ bdd9c9e`).
- [`../dotnet-ai-and-blazor-web/microsoft-extensions-ai-vectordata-and-mcp-sdk.md`](../../dotnet/ai-and-blazor/microsoft-extensions-ai-vectordata-and-mcp-sdk.md) -- `INV-015` `.NET <= 10` MCP RFC 8707 / OTel / `stdio` hygiene.
- [`../agentic-workflows/multi-agent-orchestration-and-coordination.md`](../../agentic/swarms-and-orchestration/multi-agent-orchestration-and-coordination.md) & [`../agentic-workflows/rules-hooks-plugins-and-sandboxing.md`](../../agentic/harness-and-plugins/rules-hooks-plugins-and-sandboxing.md) -- `INV-016` orchestration and prompt-injection guardrail boundaries.
- [`../multi-language-engineering/java-and-kotlin-jvm.md`](../../jvm/idioms/java-and-kotlin.md) -- `INV-020` polyglot observability cardinality hygiene.
