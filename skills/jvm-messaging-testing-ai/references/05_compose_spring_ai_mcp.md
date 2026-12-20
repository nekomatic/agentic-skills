# Compose Multiplatform, Spring AI, and MCP Java SDK

## Desktop UI, AI, and MCP Overview

## Compose Multiplatform UI, Spring AI & MCP Java SDK

Source basis: (`JetBrains/compose-multiplatform @ 68f7214` `Apache-2.0`, `spring-projects/spring-ai @ 2d24f3c` `Apache-2.0`, `modelcontextprotocol/java-sdk @ dbb9092` `MIT`).

### Compose Multiplatform Desktop & Shared UI

- Place composables, state holders, navigation, and resources inside a `shared/` module, keeping `desktopApp`, `androidApp`, and `iosApp` shells thin.
- Integrate native desktop packaging (MSI/DMG/DEB) plus macOS code signing and notarization into CI early rather than at release time to avoid late entitlement and certificate surprises.
- Hoist state out of leaf composables, keep side effects scoped to coroutine launchers tied to composition lifetimes, and avoid blocking the UI thread during Skiko rendering.

### Spring AI Observable `ChatClient`

- Construct `ChatClient.builder(chatModel, observationRegistry,...)` with Micrometer/OpenTelemetry `ObservationRegistry` enabled so token usage, latency, and errors emit consistent telemetry.
- Choose `call` (synchronous complete response) vs `stream` (reactive token streaming) explicitly based on endpoint latency and UX needs.
- Centralize RAG retrieval, conversation memory, structured logging, and safety guardrails inside `defaultAdvisors` / `AdvisorParams` rather than ad-hoc prompt string concatenation.

### MCP Java SDK Transports & API Pinning

- Choose transport deliberately:
 - `McpServer.async(McpStreamableServerTransportProvider)` for reactive streamable HTTP servers.
 - `McpServer.sync(McpStatelessServerTransport)` for horizontally scaled stateless deployments without sticky sessions.
- **Transitional API caveat**: `modelcontextprotocol/java-sdk` carries a transitional dual package surface (`server` vs `modern/server`). Pin exact SDK versions in build manifests (never `+` or `LATEST`) and inspect release notes before upgrading across minor versions.

### Checklist

- [ ] Compose apps isolate UI/state in `shared/` and validate native packaging/signing early in CI.
- [ ] `Spring AI` `ChatClient` wires `ObservationRegistry`, explicit `call` vs `stream`, and `defaultAdvisors`.
- [ ] `MCP Java SDK` versions are pinned; horizontal services use stateless transport.

## Compose Multiplatform Packaging

## `Compose Multiplatform` Architecture & Early Signing CI

Distilled from cross-source engineering best practices and official documentation.

### Thin Platform Shells Over `shared/`

- Place composables, state holders, navigation, and multiplatform resources inside `shared/`.
- Keep `desktopApp`, `androidApp`, and `iosApp` strictly as thin platform launchers and native-capability bridges (file dialogs, OS notifications, keychain/secrets).

### Early Native Packaging & Signing Pipeline

- Wire desktop installer builds (MSI/DMG/DEB) plus macOS code signing and notarization into CI **early** in the project lifecycle.
- Late discovery stalls releases on certificate entitlements, native library bundling, and Gatekeeper/SmartScreen failures.

## Spring AI ChatClient and MCP Java SDK

## `Spring AI` `ChatClient` & `MCP Java SDK` Transports

Distilled from cross-source engineering best practices and official documentation.

### Observable `Spring AI` `ChatClient` with Advisors

```java
ChatClient client = ChatClient.builder(chatModel, observationRegistry)
        .defaultAdvisors(guardrailAdvisor)
        .build();
String reply = client.prompt().user(userInput).call().content();
```

- Always wire **`ObservationRegistry`** for unified Micrometer/OTel LLM tracing.
- Centralize RAG context, memory, logging, and safety guardrails inside **`defaultAdvisors`** / `AdvisorParams`.
- Choose blocking `call` vs reactive `stream` explicitly per endpoint.

### `MCP Java SDK` Transports & Pinning

- Use **`McpServer.async(McpStreamableServerTransportProvider)`** for reactive streamable HTTP servers.
- Use **`McpServer.sync(McpStatelessServerTransport)`** for horizontally scaled stateless deployments without sticky sessions.
- **Pin exact SDK versions** (never `+`/`LATEST`) during the transitional dual `server` vs `modern/server` package surface window; audit release notes before upgrading.
