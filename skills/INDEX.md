# Complete Flat Skills Index (`133` Skills)

Progressive-disclosure catalog of all deliverable skills under `skills/<skill-name>/`. For curated project bundles see [`SELECTION-GUIDE.md`](SELECTION-GUIDE.md).

## Scopes

- [`dotnet` (`64`) -- C# 12--14 & .NET 8--10](#dotnet)
- [`agentic` (`16`) -- Agentic AI Workflows (Stack-Agnostic)](#agentic)
- [`jvm` (`11`) -- Shared Java 21+ & Kotlin JVM](#jvm)
- [`editorial` (`7`) -- Technical Writing, Docs & Visual Specs](#editorial)
- [`pl` (`6`) -- Programming Languages, Types & VMs](#pl)
- [`xstack` (`6`) -- Cross-Stack Architecture & Data](#xstack)
- [`embedded-re` (`5`) -- Embedded Reverse Engineering & Firmware](#embedded-re)
- [`kotlin` (`4`) -- Kotlin-First (KMP, Toolchain, K2 Plugins)](#kotlin)
- [`c-cpp` (`3`) -- C11/C17 & C++20/23 Native](#c-cpp)
- [`fsharp` (`3`) -- F# 8--9 Functional & Web](#fsharp)
- [`python` (`3`) -- Python 3.12+ (uv, Pydantic, Ruff)](#python)
- [`rust` (`3`) -- Rust 1.80+ (Tokio, Axum, Clippy)](#rust)
- [`audio-dsp` (`1`) -- Audio DSP, Acoustics & Plugins](#audio-dsp)
- [`utilities` (`1`) -- General Static Utilities (PDF)](#utilities)

## dotnet

**C# 12--14 & .NET 8--10** (`64` skills)

### Testing (`TUnit`/`xUnit`), Observability & Verification (`9`)

| Skill | Role | Summary |
|---|---|---|
| [`dotnet-archunit-gates`](dotnet-archunit-gates/SKILL.md) | `gates` | Run deterministic static architecture and DI-boundary gates on .NET 8 to .NET 10 solutions using a bundled Python script and... |
| [`dotnet-observability`](dotnet-observability/SKILL.md) | `tech` | Instrument, redact, tune, and diagnose .NET 8 to .NET 10 services using Serilog, NLog, Microsoft.Extensions.Logging source... |
| [`dotnet-observability-review`](dotnet-observability-review/SKILL.md) | `review` | Read-only two-pass pull request critic auditing .NET 8 to .NET 10 logging pipelines, PII redaction, secret leaks, collector... |
| [`dotnet-tcr-microcycle-pipeline`](dotnet-tcr-microcycle-pipeline/SKILL.md) | `pipeline` | Execute a capped, safety-gated TCR (Test and Commit or Revert) micro-step workflow for .NET 8, 9, or 10 small deterministic... |
| [`dotnet-tdd-chicago-pipeline`](dotnet-tdd-chicago-pipeline/SKILL.md) | `pipeline` | Execute a gated 6-phase Classical (Chicago/Detroit) state-based TDD pipeline for .NET 8, 9, or 10 using real collaborators... |
| [`dotnet-tdd-london-pipeline`](dotnet-tdd-london-pipeline/SKILL.md) | `pipeline` | Execute a gated 6-phase Mockist (London/GOOS) outside-in TDD pipeline for .NET 8, 9, or 10 using NSubstitute interaction tests... |
| [`dotnet-testing`](dotnet-testing/SKILL.md) | `tech` | Design, write, and stabilize .NET 8-10 automated tests and observability probes across TUnit, xUnit v2/v3, Aspire integration... |
| [`dotnet-testing-mutation-gates`](dotnet-testing-mutation-gates/SKILL.md) | `gates` | Run deterministic static CI gates on .NET 8 to .NET 10 test suites using a bundled Python script and Stryker .NET config template. |
| [`dotnet-testing-obs-review`](dotnet-testing-obs-review/SKILL.md) | `review` | Read-only two-pass critic auditing .NET 8-10 OpenTelemetry, FinOps sampling, health probes, graceful shutdown, response... |

### CLI, Workers, NuGet, MSBuild & Repo Hygiene (`5`)

| Skill | Role | Summary |
|---|---|---|
| [`dotnet-cli-and-nuget`](dotnet-cli-and-nuget/SKILL.md) | `tech` | Build, schedule, build-automate, package, and route .NET 8 to .NET 10 CLI applications, external process wrappers, hosted... |
| [`dotnet-cli-workers-and-nuget-gates`](dotnet-cli-workers-and-nuget-gates/SKILL.md) | `gates` | Static scanner (Python CLI + JSON policy) for .NET 8/9/10 System.CommandLine CLIs, Spectre.Console tools, Quartz.NET... |
| [`dotnet-cli-workers-and-nuget-review`](dotnet-cli-workers-and-nuget-review/SKILL.md) | `review` | Read-only Pass 2 critic auditing .NET 8-10 CLI apps (System.CommandLine, Spectre.Console), BackgroundService/Quartz.NET... |
| [`dotnet-repo-hygiene-gates`](dotnet-repo-hygiene-gates/SKILL.md) | `gates` | Run deterministic static repository hygiene checks for .NET 8 to .NET 10 agentic coding repos using a bundled Python script... |
| [`dotnet-skill-validator-gates`](dotnet-skill-validator-gates/SKILL.md) | `gates` | Validate Agent Skills directories deterministically against agentskills.io and packaged skill standards using a bundled PEP... |

### Cross-Cutting Review, Slopwatch & Architecture Gates (`5`)

| Skill | Role | Summary |
|---|---|---|
| [`dotnet-anti-slop-review`](dotnet-anti-slop-review/SKILL.md) | `review` | Read-only Pass 2 anti-slop critic auditing documentation, PR descriptions, ADRs, READMEs, and code comments for synthetic AI... |
| [`dotnet-architecture-review`](dotnet-architecture-review/SKILL.md) | `review` | Read-only two-pass critic auditing .NET 8-10 GoF/SOLID patterns, Vertical Slice vs Clean Architecture boundaries... |
| [`dotnet-pr-adversarial-review`](dotnet-pr-adversarial-review/SKILL.md) | `review` | Read-only two-pass, 4-persona adversarial PR review panel for high-risk .NET 8-10 changes (Saboteur, Security Auditor... |
| [`dotnet-slopwatch-gates`](dotnet-slopwatch-gates/SKILL.md) | `gates` | Slopwatch anti-reward-hacking static scanner (Python CLI + JSON baseline) for .NET 8/9/10 C# repositories. |
| [`dotnet-slopwatch-review`](dotnet-slopwatch-review/SKILL.md) | `review` | Read-only Pass 2 C# code anti-reward-hacking critic auditing .NET 8-10 diffs for test and compiler shortcuts: skipped tests... |

### Desktop UI (`Avalonia`/`Uno`/`MAUI`/`WPF`/`WinUI`) (`4`)

| Skill | Role | Summary |
|---|---|---|
| [`dotnet-desktop-crossplatform`](dotnet-desktop-crossplatform/SKILL.md) | `tech` | Build, architect, harden, package, and test cross-platform .NET desktop applications on .NET 8, .NET 9, and .NET 10 using... |
| [`dotnet-desktop-ui-gates`](dotnet-desktop-ui-gates/SKILL.md) | `gates` | Deterministic desktop UI static scanner (Python CLI + JSON policy template) for .NET 8/9/10 WPF, WinUI 3, Avalonia, Uno, MAUI... |
| [`dotnet-desktop-ui-review`](dotnet-desktop-ui-review/SKILL.md) | `review` | Read-only Pass 2 critic auditing .NET 8-10 Desktop UI PRs across Avalonia, Uno Platform/MVUX, MAUI Desktop/Blazor Hybrid, WPF... |
| [`dotnet-desktop-windows`](dotnet-desktop-windows/SKILL.md) | `tech` | Build, modernize, harden, and persist state in Windows-native .NET 8, .NET 9, and .NET 10 desktop clients spanning WPF, WinUI... |

### Messaging Buses, Aspire & Distributed Workflows (`4`)

| Skill | Role | Summary |
|---|---|---|
| [`dotnet-distributed-gates`](dotnet-distributed-gates/SKILL.md) | `gates` | Run deterministic static CI gates on YARP proxies, ForwardedHeaders, RabbitMQ messaging, Redis, Data Protection, and... |
| [`dotnet-distributed-review`](dotnet-distributed-review/SKILL.md) | `review` | Read-only two-pass critic auditing .NET 8-10 distributed messaging, outbox/inbox, YARP reverse proxies, ForwardedHeaders, rate... |
| [`dotnet-distributed-workflows-state`](dotnet-distributed-workflows-state/SKILL.md) | `tech` | Design and implement .NET 8-10 distributed workflows, virtual actors, durable orchestrations, state machines, and cluster... |
| [`dotnet-messaging-buses`](dotnet-messaging-buses/SKILL.md) | `tech` | Build, configure, and debug .NET 8-10 messaging buses, transactional outboxes, sagas, and Aspire AppHost orchestration across... |

### Performance, Concurrency, FP & Modern BCL (`4`)

| Skill | Role | Summary |
|---|---|---|
| [`dotnet-functional-and-bcl`](dotnet-functional-and-bcl/SKILL.md) | `tech` | Design and implement modern C# 12-14 functional cores, BCL utilities, validation, dependency injection, localization, business... |
| [`dotnet-perf-aot-gates`](dotnet-perf-aot-gates/SKILL.md) | `gates` | Run deterministic static CI gates for .NET 8 to .NET 10 performance, bounded resources, and Native AOT readiness using a... |
| [`dotnet-perf-bounds-review`](dotnet-perf-bounds-review/SKILL.md) | `review` | Read-only two-pass critic auditing .NET 8-10 hot paths, ArrayPool/Span/PipeReader memory ownership, TigerStyle... |
| [`dotnet-performance-concurrency`](dotnet-performance-concurrency/SKILL.md) | `tech` | Engineer zero-copy memory pooling, System.IO.Pipelines framing, bounded Channels and TPL Dataflow backpressure, lock-free... |

### `Microsoft.Extensions.AI`, MCP SDK & Blazor Web (`3`)

| Skill | Role | Summary |
|---|---|---|
| [`dotnet-ai-and-blazor`](dotnet-ai-and-blazor/SKILL.md) | `tech` | Build and configure .NET 8-10 AI/LLM pipelines, Model Context Protocol (MCP) C# SDK servers/clients, Blazor Web Apps... |
| [`dotnet-ai-and-blazor-gates`](dotnet-ai-and-blazor-gates/SKILL.md) | `gates` | Static scanner (Python CLI + JSON policy) for .NET 8/9/10 Microsoft.Extensions.AI, ModelContextProtocol (MCP) C# SDK, and... |
| [`dotnet-ai-and-blazor-review`](dotnet-ai-and-blazor-review/SKILL.md) | `review` | Read-only Pass 2 critic auditing .NET 8-10 Microsoft.Extensions.AI, VectorData, MCP C# SDK, and Blazor Web App PRs. |

### ASP.NET Core & HTTP Endpoints (`3`)

| Skill | Role | Summary |
|---|---|---|
| [`dotnet-aspnetcore`](dotnet-aspnetcore/SKILL.md) | `tech` | Build, configure, harden, test, and migrate ASP.NET Core web APIs, middleware pipelines, Native AOT services, file streaming... |
| [`dotnet-aspnetcore-gates`](dotnet-aspnetcore-gates/SKILL.md) | `gates` | Run deterministic static CI gates on ASP.NET Core (.NET 8 to .NET 10) APIs and middleware using a bundled Python script and... |
| [`dotnet-aspnetcore-review`](dotnet-aspnetcore-review/SKILL.md) | `review` | Read-only two-pass critic auditing ASP.NET Core .NET 8-10 APIs, middleware pipelines, validation, OpenAPI, and Native AOT... |

### EF Core, Dapper, GraphQL & Serialization (`3`)

| Skill | Role | Summary |
|---|---|---|
| [`dotnet-data-efcore`](dotnet-data-efcore/SKILL.md) | `tech` | Build, tune, harden, and migrate .NET 8, .NET 9, and .NET 10 data access, serialization, GraphQL, blob storage, and streaming... |
| [`dotnet-data-gates`](dotnet-data-gates/SKILL.md) | `gates` | Run deterministic static CI gates on EF Core, Dapper, file upload, and JSON serialization code (.NET 8 to .NET 10) using a... |
| [`dotnet-data-review`](dotnet-data-review/SKILL.md) | `review` | Read-only two-pass critic auditing .NET 8-10 serialization, System.Text.Json, custom formatters, file uploads/downloads, EF... |

### HTTP Clients, Refit, Polly & Resilience (`3`)

| Skill | Role | Summary |
|---|---|---|
| [`dotnet-httpclient`](dotnet-httpclient/SKILL.md) | `tech` | Build, configure, harden, test, and migrate outbound C# HTTP clients, resilience pipelines, declarative REST wrappers, and... |
| [`dotnet-httpclient-gates`](dotnet-httpclient-gates/SKILL.md) | `gates` | Run deterministic static CI gates on C# HttpClient, IHttpClientFactory, and Polly resilience code (.NET 8 to .NET 10) using a... |
| [`dotnet-httpclient-review`](dotnet-httpclient-review/SKILL.md) | `review` | Read-only two-pass critic auditing C#.NET 8-10 HttpClient, IHttpClientFactory, Polly resilience pipelines, Refit/Flurl... |

### Native Interop (`LibraryImport`, `CsWin32`, `ComWrappers`) (`3`)

| Skill | Role | Summary |
|---|---|---|
| [`dotnet-native-interop`](dotnet-native-interop/SKILL.md) | `tech` | Design, implement, harden, and diagnose .NET 8 to .NET 10 native interop, source-generated P/Invoke, Win32 bindings, trim-safe... |
| [`dotnet-systems-interop-gates`](dotnet-systems-interop-gates/SKILL.md) | `gates` | Static P/Invoke, concurrency, globalization, and IDisposable gate scanner (Python CLI + JSON policy) for .NET 8/9/10 libraries... |
| [`dotnet-systems-interop-review`](dotnet-systems-interop-review/SKILL.md) | `review` | Read-only Pass 2 critic auditing .NET 8-10 native interop, unsafe code, disposable lifetimes, lock-free concurrency, CPU SIMD... |

### Parsers, Grammars, Binary Formats & Templates (`3`)

| Skill | Role | Summary |
|---|---|---|
| [`dotnet-parsers`](dotnet-parsers/SKILL.md) | `tech` | Build, select, optimize, and DoS-harden .NET 8-10 text, binary, and template parsers across Parlot 2.0 source generation... |
| [`dotnet-parsers-gates`](dotnet-parsers-gates/SKILL.md) | `gates` | Run deterministic static CI gates on C# text, binary, template, and AST parsers (.NET 8 to .NET 10) using a bundled Python... |
| [`dotnet-parsers-review`](dotnet-parsers-review/SKILL.md) | `review` | Read-only two-pass critic auditing .NET 8-10 text/binary/template/AST parsers (Parlot, Pidgin, Superpower, Sprache, FParsec... |

### Realtime, gRPC, SignalR, SSE & Sockets (`3`)

| Skill | Role | Summary |
|---|---|---|
| [`dotnet-realtime-gates`](dotnet-realtime-gates/SKILL.md) | `gates` | Run deterministic static CI gates on SignalR, WebSocket, gRPC, and SSE code (.NET 8 to .NET 10) using a bundled Python script... |
| [`dotnet-realtime-review`](dotnet-realtime-review/SKILL.md) | `review` | Read-only two-pass critic auditing ASP.NET Core .NET 8-10 gRPC, SignalR, WebSockets, SSE, JSON streaming, and non-HTTP... |
| [`dotnet-realtime-rpc`](dotnet-realtime-rpc/SKILL.md) | `tech` | Build, configure, harden, and migrate .NET 8, .NET 9, and .NET 10 real-time streaming, RPC, IPC, and custom protocol transports. |

### Roslyn Analyzers, Codegen & Meta-Hygiene (`3`)

| Skill | Role | Summary |
|---|---|---|
| [`dotnet-roslyn`](dotnet-roslyn/SKILL.md) | `tech` | Build, review, debug, and package Roslyn DiagnosticAnalyzers, CodeFixProviders, IIncrementalGenerator source generators, C#... |
| [`dotnet-roslyn-gates`](dotnet-roslyn-gates/SKILL.md) | `gates` | Run deterministic static CI gates on Roslyn analyzer configuration (Directory.Build.props, BannedSymbols.txt, VSTHRD... |
| [`dotnet-roslyn-review`](dotnet-roslyn-review/SKILL.md) | `review` | Read-only two-pass critic auditing .NET 8-10 Roslyn analyzers, IIncrementalGenerator, interceptors, syntax rewriters... |

### Security, AuthN/AuthZ, DPoP & Secrets (`3`)

| Skill | Role | Summary |
|---|---|---|
| [`dotnet-security`](dotnet-security/SKILL.md) | `tech` | Build, configure, harden, and migrate ASP.NET Core and C# security, identity, cryptography, certificate, secret-management... |
| [`dotnet-security-gates`](dotnet-security-gates/SKILL.md) | `gates` | Run deterministic static security gates on .NET 8 to .NET 10 projects using a bundled Python script and... |
| [`dotnet-security-review`](dotnet-security-review/SKILL.md) | `review` | Read-only two-pass security critic auditing ASP.NET Core .NET 8-10 authn/authz, OIDC/BFF, JWT, mTLS, DPoP, secrets, PII... |

### Thematic Packs (Docs/Media, SaaS Integrations, GameDev) (`3`)

| Skill | Role | Summary |
|---|---|---|
| [`dotnet-documents-media`](dotnet-documents-media/SKILL.md) | `tech` | Extract, generate, resize, sign, send, and full-text index documents, images, and email messages in .NET 8 to .NET 10 using... |
| [`dotnet-gamedev`](dotnet-gamedev/SKILL.md) | `tech` | Architect and optimize .NET 8 to .NET 10 game loops, rendering, input handling, asset loading, and zero-allocation runtime... |
| [`dotnet-integrations-saas`](dotnet-integrations-saas/SKILL.md) | `tech` | Integrate payment billing and cloud communications SaaS APIs safely in .NET 8 to .NET 10 services with cryptographic webhook... |

### Visual Studio IDE & VSSDK Extensibility (`3`)

| Skill | Role | Summary |
|---|---|---|
| [`dotnet-vs-ide`](dotnet-vs-ide/SKILL.md) | `tech` | Build, debug, and migrate Visual Studio IDE (Community, Pro, Enterprise on Windows) extensions in C# across classic in-process... |
| [`dotnet-vs-ide-gates`](dotnet-vs-ide-gates/SKILL.md) | `gates` | Run a deterministic PEP 723 Python static scanner and JSON policy gate (VSE001-VSE008) against Visual Studio IDE C# extension... |
| [`dotnet-vs-ide-review`](dotnet-vs-ide-review/SKILL.md) | `review` | Read-only Pass 2 PR critic emitting BLOCK, CONCERNS, or CLEAN verdicts with inline unified diffs for Visual Studio IDE C#... |

## agentic

**Agentic AI Workflows (Stack-Agnostic)** (`16` skills)

### Harness, AGENTS.md, Hooks & Plugins (`7`)

| Skill | Role | Summary |
|---|---|---|
| [`agentic-harness`](agentic-harness/SKILL.md) | `tech` | Configure coding-agent instruction hierarchies, lifecycle hooks, folder trust, and least-privilege sandboxes across Claude... |
| [`agentic-harness-agents-md-review`](agentic-harness-agents-md-review/SKILL.md) | `review` | Read-only Pass 2 critic auditing root and nested AGENTS.md, CLAUDE.md, GEMINI.md, and scoped rule files across AI coding... |
| [`agentic-harness-hygiene-gates`](agentic-harness-hygiene-gates/SKILL.md) | `gates` | Stack-agnostic static scanner (Python CLI + JSON policy) for AI coding agent instruction files, lifecycle hooks, plugin... |
| [`agentic-harness-plugins-gates`](agentic-harness-plugins-gates/SKILL.md) | `gates` | Cross-provider static scanner (Python CLI + JSON policy) for AI coding agent plugin packages targeting Antigravity, Claude... |
| [`agentic-harness-plugins-review`](agentic-harness-plugins-review/SKILL.md) | `review` | Read-only Pass 2 critic auditing cross-provider agentic plugin bundles (Antigravity, Claude Code, Gemini CLI, Cursor, Copilot). |
| [`agentic-harness-skill-creator-gates`](agentic-harness-skill-creator-gates/SKILL.md) | `gates` | Scaffold, validate, and package reusable Agent Skills with bundled Python helper scripts (init_skill.py, quick_validate.py... |
| [`agentic-plugins`](agentic-plugins/SKILL.md) | `tech` | Package, secure, and distribute reusable multi-harness agentic plugins across Antigravity, Claude Code, Gemini CLI, Cursor... |

### Planning, Specs (SDD/RPI) & Execution Policy (`2`)

| Skill | Role | Summary |
|---|---|---|
| [`agentic-execution-policy`](agentic-execution-policy/SKILL.md) | `tech` | Apply the 8-step approval-gated execution governance discipline (Recall, Propose, Brainstorm, Approve, Record, Execute... |
| [`agentic-planning-rpi`](agentic-planning-rpi/SKILL.md) | `tech` | Structure ambiguous goals into verified diffs using Spec-Driven Development (SDD), Research-Plan-Implement (RPI) checkpoints... |

### Iterative Loops, Safety Gates, Evals & Debugging (`4`)

| Skill | Role | Summary |
|---|---|---|
| [`agentic-loop-orchestration-review`](agentic-loop-orchestration-review/SKILL.md) | `review` | Read-only Pass 2 critic auditing autonomous Ralph loops, circuit breakers, headless CI runners, ADK/swarm orchestration, and... |
| [`agentic-loop-safety-gates`](agentic-loop-safety-gates/SKILL.md) | `gates` | Stack-agnostic static scanner (Python CLI + JSON policy) for autonomous agent loops, headless CI workflows, Docker exec... |
| [`agentic-loops-evals`](agentic-loops-evals/SKILL.md) | `tech` | Design bounded autonomous coding loops, headless CI agent runners, root-cause debugging protocols, and tiered evaluation suites. |
| [`agentic-step-back`](agentic-step-back/SKILL.md) | `tech` | Break out of repetitive debugging or research dead ends using the 5-step Step-Back Protocol, 3-Retry Tunnel-Vision Trigger... |

### Multi-Agent Swarms & Orchestration (`1`)

| Skill | Role | Summary |
|---|---|---|
| [`agentic-swarms`](agentic-swarms/SKILL.md) | `tech` | Architect and coordinate multi-agent workflows, code-driven DAGs, runtime SDK guardrails, and message-board swarms. |

### Context, Memory, Workflows & Clean Code (`2`)

| Skill | Role | Summary |
|---|---|---|
| [`agentic-context-memory`](agentic-context-memory/SKILL.md) | `tech` | Engineer context budgets, progressive-disclosure indexes, persistent memory stores, and hardened tool boundaries for AI coding... |
| [`agentic-core-workflow-review`](agentic-core-workflow-review/SKILL.md) | `review` | Read-only Pass 2 critic auditing CLAUDE.md, AGENTS.md, specs, hooks, plugins, sandboxes, and persistent memory (stack-agnostic). |

## jvm

**Shared Java 21+ & Kotlin JVM** (`11` skills)

| Skill | Role | Summary |
|---|---|---|
| [`jvm-core`](jvm-core/SKILL.md) | `tech` | Core Java 21+ and Kotlin JVM engineering across sealed ADTs, Virtual Threads, ScopedValue, Error Prone, BigDecimal safety... |
| [`jvm-core-gates`](jvm-core-gates/SKILL.md) | `gates` | Deterministic Python static scanner and JSON policy for Java 21+ (Spring Boot, Error Prone, Virtual Threads) and Kotlin (Ktor... |
| [`jvm-core-review`](jvm-core-review/SKILL.md) | `review` | Read-only Pass 2 critic auditing Java 21+ (Spring Boot, Error Prone, Virtual Threads) and Kotlin (Ktor, Arrow-kt, IntelliJ... |
| [`jvm-gradle`](jvm-gradle/SKILL.md) | `tech` | Audit and modernize Gradle builds (Kotlin DSL, version catalogs, convention plugins, configuration cache, build cache, task... |
| [`jvm-jetbrains-plugin-development`](jvm-jetbrains-plugin-development/SKILL.md) | `tech` | Develop, debug, and migrate JetBrains IntelliJ Platform plugins using supported public SDK APIs (plugin.xml, services... |
| [`jvm-messaging-testing-ai`](jvm-messaging-testing-ai/SKILL.md) | `tech` | JVM event streaming, resilience, durable workflows, actors, ultra-low-latency buffers, incremental codegen, static analyzers... |
| [`jvm-messaging-testing-and-ai-gates`](jvm-messaging-testing-and-ai-gates/SKILL.md) | `gates` | Deterministic Python static scanner and JSON policy for JVM Kafka, Resilience4j, Temporal Java SDK, Apache Pekko, Agrona, KSP... |
| [`jvm-messaging-testing-and-ai-review`](jvm-messaging-testing-and-ai-review/SKILL.md) | `review` | Read-only Pass 2 critic auditing JVM messaging, resilience, benchmarking, KSP codegen, testing, Compose UI, and AI/MCP... |
| [`jvm-web-data-and-security-gates`](jvm-web-data-and-security-gates/SKILL.md) | `gates` | Deterministic Python static scanner and JSON policy for JVM web, gRPC, Netty 4.2, OkHttp, Spring Security/Gateway, JPA/JDBC... |
| [`jvm-web-data-and-security-review`](jvm-web-data-and-security-review/SKILL.md) | `review` | Read-only Pass 2 critic auditing JVM web, gRPC, Netty 4.2, OkHttp, Spring Security/Gateway, Micronaut, Spring Data JPA/JDBC... |
| [`jvm-web-data-security`](jvm-web-data-security/SKILL.md) | `tech` | Hardened JVM web, networking, security, persistence, migrations, and serialization across Spring Security OAuth2/OIDC/CSRF... |

## editorial

**Technical Writing, Docs & Visual Specs** (`7` skills)

| Skill | Role | Summary |
|---|---|---|
| [`editorial-anti-slop-style`](editorial-anti-slop-style/SKILL.md) | `style` | Run a Pass 2 anti-slop prose and documentation hygiene check inspired by WP:AISIGNS and avoid-ai-writing, backed by a... |
| [`editorial-ap-vs-cmos-style`](editorial-ap-vs-cmos-style/SKILL.md) | `style` | Opt-in editorial house-style selector that explicitly separates AP Style from Chicago Manual of Style (CMOS... |
| [`editorial-ascii-inspector-gates`](editorial-ascii-inspector-gates/SKILL.md) | `gates` | ASCII diagram rendering and alignment verification with Python helper. |
| [`editorial-diagrams-and-visuals`](editorial-diagrams-and-visuals/SKILL.md) | `tech` | Create, analyze, theme, and embed contrast-safe diagrams, charts, cards, and UI wireframes across documd visual engines... |
| [`editorial-ste100-style`](editorial-ste100-style/SKILL.md) | `style` | Apply ASD-STE100 Simplified Technical English Issue 9 principles to SKILL.md instructions, runbooks, and safety procedures... |
| [`editorial-technical-writing`](editorial-technical-writing/SKILL.md) | `tech` | Structure, specify, simplify, and lint technical documentation using four complementary foundations: Diataxis four-quadrant... |
| [`editorial-ui-wcag-style`](editorial-ui-wcag-style/SKILL.md) | `style` | Govern Blazor, Razor, and web UI styling with a root DESIGN.md token contract, anti-UI-slop hard gates, and WCAG 2.2 Level AA... |

## pl

**Programming Languages, Types & VMs** (`6` skills)

| Skill | Role | Summary |
|---|---|---|
| [`pl-compilers-and-vms`](pl-compilers-and-vms/SKILL.md) | `tech` | Design, optimize, verify, and harden language-agnostic AST-to-compute-graph IRs, equality saturation (egg and egglog), acyclic... |
| [`pl-compilers-vms-gates`](pl-compilers-vms-gates/SKILL.md) | `gates` | Language-agnostic static scanner (Python CLI + JSON policy) for compiler IRs, equality-saturation e-graphs, acyclic aegraphs... |
| [`pl-compilers-vms-review`](pl-compilers-vms-review/SKILL.md) | `review` | Read-only Pass 2 critic auditing compute-graph IRs, hash-consing, e-graphs/aegraphs, MLIR lowering, dispatch-region fusion... |
| [`pl-types-and-effects`](pl-types-and-effects/SKILL.md) | `tech` | Design, implement, and verify language-agnostic static type checkers, inference engines, algebraic effect systems, scope... |
| [`pl-types-and-effects-gates`](pl-types-and-effects-gates/SKILL.md) | `gates` | Language-agnostic static scanner (Python CLI + JSON policy) for compiler type checkers, Hindley-Milner inference, algebraic... |
| [`pl-types-and-effects-review`](pl-types-and-effects-review/SKILL.md) | `review` | Read-only Pass 2 critic auditing type-system implementations, Hindley-Milner inference, bidirectional checking, algebraic... |

## xstack

**Cross-Stack Architecture & Data** (`6` skills)

| Skill | Role | Summary |
|---|---|---|
| [`xstack-databases-and-orms-gates`](xstack-databases-and-orms-gates/SKILL.md) | `gates` | Cross-stack static scanner (Python CLI + JSON policy) for relational ORMs (EF Core, Marten, DapperAOT, jOOQ, Exposed... |
| [`xstack-databases-and-orms-review`](xstack-databases-and-orms-review/SKILL.md) | `review` | Read-only Pass 2 critic auditing cross-stack relational ORMs, SQL migrations, and non-relational databases (EF Core, Marten... |
| [`xstack-databases-orms`](xstack-databases-orms/SKILL.md) | `tech` | Design, implement, optimize, and migrate cross-stack relational ORMs, SQL layers, and polyglot non-relational databases across... |
| [`xstack-web-messaging-and-di-gates`](xstack-web-messaging-and-di-gates/SKILL.md) | `gates` | Cross-stack static scanner (Python CLI + JSON policy) for Web APIs (FastAPI, Axum, Falco, Quarkus), messaging (NATS JetStream... |
| [`xstack-web-messaging-and-di-review`](xstack-web-messaging-and-di-review/SKILL.md) | `review` | Read-only Pass 2 critic auditing cross-stack web APIs, message brokers, and dependency-injection containers (ASP.NET Core... |
| [`xstack-web-messaging-di`](xstack-web-messaging-di/SKILL.md) | `tech` | Design, implement, and harden cross-stack Web APIs, messaging systems, task queues, and dependency-injection composition roots... |

## embedded-re

**Embedded Reverse Engineering & Firmware** (`5` skills)

| Skill | Role | Summary |
|---|---|---|
| [`embedded-re-clean-room-and-poi`](embedded-re-clean-room-and-poi/SKILL.md) | `tech` | Run strict clean-room/dirty-room firmware re-engineering pipelines, Iron-Curtain specification sanitization, and POI-guided... |
| [`embedded-re-devils-advocate-review`](embedded-re-devils-advocate-review/SKILL.md) | `review` | Adversarial review of disassembly claims and unverified firmware assumptions. |
| [`embedded-re-errata-review`](embedded-re-errata-review/SKILL.md) | `review` | Two-pass audit of clean-room errata, hardware quirks, and register specs. |
| [`embedded-re-m68k-firmware`](embedded-re-m68k-firmware/SKILL.md) | `tech` | Reverse-engineer, annotate, verify, and map Motorola 68000 / Toshiba TMP68301 dual-CPU firmware images using IRA, VASM, angr... |
| [`embedded-re-poi-authoring-gates`](embedded-re-poi-authoring-gates/SKILL.md) | `gates` | Firmware POI navigation and drift-check script validation. |

## kotlin

**Kotlin-First (KMP, Toolchain, K2 Plugins)** (`4` skills)

| Skill | Role | Summary |
|---|---|---|
| [`kotlin-compiler-plugins`](kotlin-compiler-plugins/SKILL.md) | `tech` | Design, scaffold, test, and maintain Kotlin K2 compiler plugins (FIR and IR extensions, AutoService/KSP registration... |
| [`kotlin-libraries-and-kmp`](kotlin-libraries-and-kmp/SKILL.md) | `tech` | Scaffold, publish, migrate, and build UI for Kotlin and Kotlin Multiplatform (KMP) libraries: production OSS bootup... |
| [`kotlin-native-build-perf-gates`](kotlin-native-build-perf-gates/SKILL.md) | `gates` | Diagnose and speed up Kotlin/Native iOS compilation and linking in Kotlin Multiplatform projects (linkDebug*/linkRelease*... |
| [`kotlin-toolchain`](kotlin-toolchain/SKILL.md) | `tech` | Configure, build, test, and extend Kotlin and Java projects with JetBrains Kotlin Toolchain (project.yaml, module.yaml, module... |

## c-cpp

**C11/C17 & C++20/23 Native** (`3` skills)

| Skill | Role | Summary |
|---|---|---|
| [`c-cpp`](c-cpp/SKILL.md) | `tech` | Build, debug, and harden native C11/C17 and Modern C++20/23 systems libraries, event-loop daemons, and C ABI boundaries using... |
| [`c-cpp-core-gates`](c-cpp-core-gates/SKILL.md) | `gates` | Deterministic Python CLI static scanner and JSON policy checker for native C (libuv) and Modern C++20/23 (Abseil) source and... |
| [`c-cpp-core-review`](c-cpp-core-review/SKILL.md) | `review` | Read-only Pass 2 critic auditing C11/C17 (libuv) and Modern C++20/23 (Abseil/RAII) pull requests and diffs without modifying... |

## fsharp

**F# 8--9 Functional & Web** (`3` skills)

| Skill | Role | Summary |
|---|---|---|
| [`fsharp`](fsharp/SKILL.md) | `tech` | Build, architect, and harden F# 8, 9, and 10 applications on .NET 8, 9, and 10 using FsToolkit.ErrorHandling railway CEs... |
| [`fsharp-gates`](fsharp-gates/SKILL.md) | `gates` | Static scanner (Python CLI + JSON policy) for F# 8/9/10 projects on .NET 8/9/10 using FsToolkit.ErrorHandling and Giraffe. |
| [`fsharp-review`](fsharp-review/SKILL.md) | `review` | Read-only Pass 2 critic auditing F# (.NET 8/9/10) libraries, FsToolkit.ErrorHandling computation expressions, Giraffe web... |

## python

**Python 3.12+ (uv, Pydantic, Ruff)** (`3` skills)

| Skill | Role | Summary |
|---|---|---|
| [`python`](python/SKILL.md) | `tech` | Build, harden, and migrate production Python 3.12+ services, APIs, data pipelines, and standalone uv/PEP 723 scripts using... |
| [`python-core-gates`](python-core-gates/SKILL.md) | `gates` | Static scanner (Python CLI + JSON policy) for Python 3.12+ services, Pydantic v2 DTOs, Ruff CI rules, asyncio TaskGroup... |
| [`python-core-review`](python-core-review/SKILL.md) | `review` | Read-only Pass 2 critic auditing Python 3.12+, Pydantic v2, Ruff configs, asyncio concurrency, and security hygiene. |

## rust

**Rust 1.80+ (Tokio, Axum, Clippy)** (`3` skills)

| Skill | Role | Summary |
|---|---|---|
| [`rust`](rust/SKILL.md) | `tech` | Build, debug, and architect production Rust (1.80+, edition 2021+) systems and async services covering ownership, typestate... |
| [`rust-core-gates`](rust-core-gates/SKILL.md) | `gates` | Static scanner (Python CLI + JSON policy) for Rust, Tokio async runtimes, and Clippy lint governance. |
| [`rust-core-review`](rust-core-review/SKILL.md) | `review` | Read-only Pass 2 critic auditing Rust (1.80+, edition 2021+) and Tokio native code. |

## audio-dsp

**Audio DSP, Acoustics & Plugins** (`1` skills)

| Skill | Role | Summary |
|---|---|---|
| [`audio-dsp`](audio-dsp/SKILL.md) | `tech` | Design, optimize, and host real-time and offline audio DSP across C++17/20, Rust, EEL2, and embedded STM32 Cortex-M MCUs. |

## utilities

**General Static Utilities (PDF)** (`1` skills)

| Skill | Role | Summary |
|---|---|---|
| [`utilities-pdf-processing-gates`](utilities-pdf-processing-gates/SKILL.md) | `gates` | PDF text, metadata, and structure inspection using Python helper scripts. |

