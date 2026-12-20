# Skills Selection Guide (Niche Tech Stacks & Agentic Workflows)

Cherry-pick **`4--9` collective skills + companions** for your project instead of installing all `133` directories. Every skill under `skills/<skill-name>/` is 100% self-contained.

## Selection Rule of Thumb

1. Pick **`1--2` agentic workflow collectives** (`agentic-harness`, `agentic-planning-rpi`, `agentic-loops-evals`, `agentic-swarms`, `editorial-*`) matching how your team operates.
2. Pick **`1--4` language/vertical collective hubs** matching your runtime (`dotnet-*`, `fsharp`, `kotlin-*`, `jvm-*`, `c-cpp`, `rust`, `python`, `embedded-re-*`, `audio-dsp`).
3. Add standalone **`-review`** and **`-gates`** companions for read-only PR audits and deterministic CI enforcement.

## Axis 1: Niche Tech-Stack Starter Bundles

### ASP.NET Core Native AOT Microservice (`.NET 8--10`)
- **When to use**: Collective Minimal API / AOT / YARP hub, Data/DapperAOT/STJ, OpenTelemetry/logging, testing, and security/PR gates.
- **Skills**: [`dotnet-aspnetcore`](dotnet-aspnetcore/SKILL.md), [`dotnet-aspnetcore-review`](dotnet-aspnetcore-review/SKILL.md), [`dotnet-aspnetcore-gates`](dotnet-aspnetcore-gates/SKILL.md), [`dotnet-data-efcore`](dotnet-data-efcore/SKILL.md), [`dotnet-observability`](dotnet-observability/SKILL.md), [`dotnet-observability-review`](dotnet-observability-review/SKILL.md), [`dotnet-testing`](dotnet-testing/SKILL.md), [`dotnet-security-review`](dotnet-security-review/SKILL.md)

### EF Core + Enterprise ASP.NET Core Service (`.NET 8--10`)
- **When to use**: EF Core specifications/migrations, HTTP client resilience, ASP.NET Core endpoints, security gates, and testing.
- **Skills**: [`dotnet-data-efcore`](dotnet-data-efcore/SKILL.md), [`dotnet-data-review`](dotnet-data-review/SKILL.md), [`dotnet-data-gates`](dotnet-data-gates/SKILL.md), [`dotnet-aspnetcore`](dotnet-aspnetcore/SKILL.md), [`dotnet-aspnetcore-review`](dotnet-aspnetcore-review/SKILL.md), [`dotnet-httpclient`](dotnet-httpclient/SKILL.md), [`dotnet-httpclient-review`](dotnet-httpclient-review/SKILL.md), [`dotnet-testing`](dotnet-testing/SKILL.md), [`dotnet-observability-review`](dotnet-observability-review/SKILL.md)

### Messaging, Distributed Workflows & AI / Blazor Services (`.NET 8--10`)
- **When to use**: Aspire/MassTransit/NATS buses, Orleans/Temporal/Dapr/Redis state, gRPC/SignalR/SSE, MEAI/MCP, and Blazor Web.
- **Skills**: [`dotnet-messaging-buses`](dotnet-messaging-buses/SKILL.md), [`dotnet-distributed-workflows-state`](dotnet-distributed-workflows-state/SKILL.md), [`dotnet-distributed-review`](dotnet-distributed-review/SKILL.md), [`dotnet-distributed-gates`](dotnet-distributed-gates/SKILL.md), [`dotnet-realtime-rpc`](dotnet-realtime-rpc/SKILL.md), [`dotnet-ai-and-blazor`](dotnet-ai-and-blazor/SKILL.md), [`dotnet-ai-and-blazor-review`](dotnet-ai-and-blazor-review/SKILL.md)

### Roslyn Analyzers, Parsers & VS IDE Extensions (`.NET 8--10`)
- **When to use**: Collective Roslyn/Fody/NDepend hub, Parlot/Pidgin/Superpower/binary parsers, VSSDK/VSExtensibility, and static CI gates.
- **Skills**: [`dotnet-roslyn`](dotnet-roslyn/SKILL.md), [`dotnet-roslyn-review`](dotnet-roslyn-review/SKILL.md), [`dotnet-roslyn-gates`](dotnet-roslyn-gates/SKILL.md), [`dotnet-parsers`](dotnet-parsers/SKILL.md), [`dotnet-parsers-review`](dotnet-parsers-review/SKILL.md), [`dotnet-parsers-gates`](dotnet-parsers-gates/SKILL.md), [`dotnet-vs-ide`](dotnet-vs-ide/SKILL.md), [`dotnet-vs-ide-review`](dotnet-vs-ide-review/SKILL.md), [`dotnet-vs-ide-gates`](dotnet-vs-ide-gates/SKILL.md)

### Desktop UI, Native Interop & High-Performance Systems (`.NET 8--10`)
- **When to use**: Avalonia/Uno/MAUI or WPF/WinUI 3 UI, Span/Pipelines/Channels/SIMD perf, LibraryImport/ComWrappers interop, and CLI/NuGet packaging.
- **Skills**: [`dotnet-desktop-crossplatform`](dotnet-desktop-crossplatform/SKILL.md), [`dotnet-desktop-windows`](dotnet-desktop-windows/SKILL.md), [`dotnet-desktop-ui-review`](dotnet-desktop-ui-review/SKILL.md), [`dotnet-performance-concurrency`](dotnet-performance-concurrency/SKILL.md), [`dotnet-perf-bounds-review`](dotnet-perf-bounds-review/SKILL.md), [`dotnet-native-interop`](dotnet-native-interop/SKILL.md), [`dotnet-cli-and-nuget`](dotnet-cli-and-nuget/SKILL.md), [`dotnet-functional-and-bcl`](dotnet-functional-and-bcl/SKILL.md)

### F# Functional Web API (`F# 8--9`)
- **When to use**: Pure F# idioms, Giraffe/Falco, strict nullness (`voption`), plus shared `.NET` EF/TUnit tooling.
- **Skills**: [`fsharp`](fsharp/SKILL.md), [`fsharp-review`](fsharp-review/SKILL.md), [`fsharp-gates`](fsharp-gates/SKILL.md), [`dotnet-data-efcore`](dotnet-data-efcore/SKILL.md), [`dotnet-testing`](dotnet-testing/SKILL.md)

### Kotlin K2 Compiler Plugin, Toolchain & Multiplatform Library
- **When to use**: Kotlin-first K2 FIR/IR compiler plugins, Gradle/Toolchain authoring, Maven Central publishing, KMP, and native perf gates.
- **Skills**: [`kotlin-toolchain`](kotlin-toolchain/SKILL.md), [`kotlin-compiler-plugins`](kotlin-compiler-plugins/SKILL.md), [`kotlin-libraries-and-kmp`](kotlin-libraries-and-kmp/SKILL.md), [`jvm-gradle`](jvm-gradle/SKILL.md), [`kotlin-native-build-perf-gates`](kotlin-native-build-perf-gates/SKILL.md), [`jvm-jetbrains-plugin-development`](jvm-jetbrains-plugin-development/SKILL.md)

### Shared Java 21+ / Kotlin Spring Boot & Kafka Service
- **When to use**: Java 21+ / Kotlin core, Spring Boot/Ktor, JPA/Flyway/Jackson, Kafka/Temporal/Agrona, security, and Gradle hygiene.
- **Skills**: [`jvm-core`](jvm-core/SKILL.md), [`jvm-web-data-security`](jvm-web-data-security/SKILL.md), [`jvm-messaging-testing-ai`](jvm-messaging-testing-ai/SKILL.md), [`jvm-gradle`](jvm-gradle/SKILL.md), [`jvm-web-data-and-security-review`](jvm-web-data-and-security-review/SKILL.md), [`jvm-web-data-and-security-gates`](jvm-web-data-and-security-gates/SKILL.md)

### C++ / Rust Lock-Free Real-Time Audio Plugin (`CLAP` / `VST3`)
- **When to use**: Audio DSP equations, ADAA/fixed-point optimization, zero-allocation C++/Rust DSP rules, and Clippy gates.
- **Skills**: [`audio-dsp`](audio-dsp/SKILL.md), [`c-cpp`](c-cpp/SKILL.md), [`c-cpp-core-review`](c-cpp-core-review/SKILL.md), [`c-cpp-core-gates`](c-cpp-core-gates/SKILL.md), [`rust`](rust/SKILL.md), [`rust-core-review`](rust-core-review/SKILL.md), [`rust-core-gates`](rust-core-gates/SKILL.md)

### Embedded M68k Clean-Room Emulator & Firmware Analysis
- **When to use**: Clean-room reverse engineering, M68k toolchain, TMP68301 HAL, dual-CPU memory maps, POI tracing, and errata review.
- **Skills**: [`embedded-re-m68k-firmware`](embedded-re-m68k-firmware/SKILL.md), [`embedded-re-clean-room-and-poi`](embedded-re-clean-room-and-poi/SKILL.md), [`embedded-re-poi-authoring-gates`](embedded-re-poi-authoring-gates/SKILL.md), [`embedded-re-devils-advocate-review`](embedded-re-devils-advocate-review/SKILL.md), [`embedded-re-errata-review`](embedded-re-errata-review/SKILL.md)

### Python Modern Service (`3.12+` / `uv` / Pydantic / Ruff) & Cross-Stack PL
- **When to use**: Fast `uv` + Pydantic v2 + Ruff async/concurrency standards, cross-stack DB/web architecture, review, and static gates.
- **Skills**: [`python`](python/SKILL.md), [`python-core-review`](python-core-review/SKILL.md), [`python-core-gates`](python-core-gates/SKILL.md), [`xstack-databases-orms`](xstack-databases-orms/SKILL.md), [`xstack-web-messaging-di`](xstack-web-messaging-di/SKILL.md), [`pl-types-and-effects`](pl-types-and-effects/SKILL.md), [`pl-compilers-and-vms`](pl-compilers-and-vms/SKILL.md)

## Axis 2: Agentic Workflow & Editorial Starter Bundles

### Repository Harness, Plugins & Standing Rules Setup
- **When to use**: Single-source `AGENTS.md`, hook JSON/sandboxing rules, plugin hygiene, skill creation, and `24 KB` budget gates.
- **Skills**: [`agentic-harness`](agentic-harness/SKILL.md), [`agentic-plugins`](agentic-plugins/SKILL.md), [`agentic-harness-hygiene-gates`](agentic-harness-hygiene-gates/SKILL.md), [`agentic-harness-plugins-gates`](agentic-harness-plugins-gates/SKILL.md), [`agentic-harness-skill-creator-gates`](agentic-harness-skill-creator-gates/SKILL.md), [`agentic-harness-agents-md-review`](agentic-harness-agents-md-review/SKILL.md), [`agentic-harness-plugins-review`](agentic-harness-plugins-review/SKILL.md)

### Solo Spec-Driven & RPI Feature Delivery
- **When to use**: Brainstorming/EARS requirements, SDD planning, 6-phase RPI delivery, 8-step execution policy, and step-back recovery.
- **Skills**: [`agentic-planning-rpi`](agentic-planning-rpi/SKILL.md), [`agentic-execution-policy`](agentic-execution-policy/SKILL.md), [`agentic-step-back`](agentic-step-back/SKILL.md), [`agentic-core-workflow-review`](agentic-core-workflow-review/SKILL.md)

### Autonomous CI Ralph Loops & Evaluation Rigor
- **When to use**: Circuit breakers, stagnation guards, headless CLI CI automation, safety gates, and `pass^k` / reward-hacking evals.
- **Skills**: [`agentic-loops-evals`](agentic-loops-evals/SKILL.md), [`agentic-loop-safety-gates`](agentic-loop-safety-gates/SKILL.md), [`agentic-loop-orchestration-review`](agentic-loop-orchestration-review/SKILL.md), [`agentic-step-back`](agentic-step-back/SKILL.md)

### Multi-Agent Swarms & Context/Memory Governance
- **When to use**: Swarm message-board isolation, code-driven DAG model tiering, context compaction, and clean code.
- **Skills**: [`agentic-swarms`](agentic-swarms/SKILL.md), [`agentic-context-memory`](agentic-context-memory/SKILL.md), [`agentic-core-workflow-review`](agentic-core-workflow-review/SKILL.md), [`agentic-harness`](agentic-harness/SKILL.md)

### Technical Documentation, Architecture Diagrams & Editorial Polish
- **When to use**: Diataxis docs, EARS clauses, ISO 24495, Graphviz/DocuMD visuals, anti-slop Pass 2 gate, WCAG UI, and ASCII checks.
- **Skills**: [`editorial-technical-writing`](editorial-technical-writing/SKILL.md), [`editorial-diagrams-and-visuals`](editorial-diagrams-and-visuals/SKILL.md), [`editorial-ui-wcag-style`](editorial-ui-wcag-style/SKILL.md), [`editorial-anti-slop-style`](editorial-anti-slop-style/SKILL.md), [`editorial-ste100-style`](editorial-ste100-style/SKILL.md), [`editorial-ascii-inspector-gates`](editorial-ascii-inspector-gates/SKILL.md)

## Minimal PowerShell Copy-Install Helper

```powershell
param(
    [Parameter(Mandatory)][string]$SourceSkillsDir,
    [Parameter(Mandatory)][string]$TargetSkillsDir,
    [Parameter(Mandatory)][string[]]$Skills
)
$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Path $TargetSkillsDir -Force | Out-Null
foreach ($name in $Skills) {
    $src = Join-Path $SourceSkillsDir $name
    if (-not (Test-Path -LiteralPath $src)) { throw "Unknown skill: $name" }
    $dst = Join-Path $TargetSkillsDir $name
    if (Test-Path -LiteralPath $dst) { Remove-Item -LiteralPath $dst -Recurse -Force }
    Copy-Item -LiteralPath $src -Destination $dst -Recurse
}
```
