# .NET 8--10 Ecosystem Capability Atlas & Routing Matrix

## Contents

- [Overview](#overview)
- [1. Domain-to-Technology Routing Table](#1-domain-to-technology-routing-table)
- [2. Competing Technology Trade-Off Summary](#2-competing-technology-trade-off-summary)
- [3. Native AOT & License Watchlist](#3-native-aot--license-watchlist)
- [4. Cross-Cutting C# Engineering Defaults](#4-cross-cutting-c-engineering-defaults)

## Overview

Use this concise atlas to select compatible `.NET 8`, `.NET 9`, and `.NET 10`
libraries before adding `<PackageReference>` entries to a solution. Install
only the minimal package set matching your actual runtime requirements.

## 1. Domain-to-Technology Routing Table

| Domain / Need | Recommended `.NET 8--10` Baseline | Native AOT |
| --- | --- | --- |
| HTTP APIs & proxies | Minimal APIs (`MapGroup`, `TypedResults`, `.NET 10` `AddValidation`), `YARP` | `[+]` With `CreateSlimBuilder` + RDG + `JsonSerializerContext` |
| Auth & hardening | Cookie/OIDC/JWT Bearer, `MapIdentityApi`, `OpenIddict`, `AddRedaction` | `[+]` Core APIs; verify third-party auth servers |
| Outbound HTTP | `IHttpClientFactory`, `Polly` v8, `Refit` | `[+]` With source-gen JSON |
| Realtime & RPC | `gRPC`, `SignalR`, SSE (`TypedResults.ServerSentEvents` in `.NET 10`), WebSockets | `[+]` gRPC / SSE; check SignalR packs |
| Data & serialization | `System.Text.Json` source-gen, `MemoryPack`, `Dapper.AOT`, `EF Core` 8--10 | `[+]` STJ/MemoryPack/Dapper.AOT; `[ ]` EF Core AOT |
| Messaging & actors | `MassTransit`, `Wolverine`, `NATS`, `Dapr`, `Orleans` | `[ ]` Check serializer & transport |
| Orchestration & config | `.NET Aspire`, `C# 12--14`, `System.Threading.Lock`, `.slnx`, CPM | `[+]` |
| Observability & tests | `OpenTelemetry`, `[LoggerMessage]`, `TUnit` / `xUnit`, `Testcontainers`, `BenchmarkDotNet` | `[+]` `[LoggerMessage]` & `TUnit` |
| Roslyn & parsers | `IIncrementalGenerator`, `BannedApiAnalyzers`, `Parlot`, `Pidgin` | `[+]` Build-time (`netstandard2.0`) / runtime |
| Native interop | `[LibraryImport]`, `CsWin32`, `ComWrappers`, `[UnmanagedCallersOnly]`, `SafeHandle` | `[+]` With `DisableRuntimeMarshalling` |
| CLIs & workers | `System.CommandLine` 2.0 GA, `Spectre.Console`, `CliWrap`, `PeriodicTimer`, `Quartz.NET` v4 | `[+]` `System.CommandLine` 2.0 GA |
| NuGet & build | `PublicApiAnalyzers`, `EnablePackageValidation`, `SourceLink`, `PolySharp`, `Cake.Frosting` | `[+]` Library flags `IsAotCompatible` |

## 2. Competing Technology Trade-Off Summary

| Decision | Option A | Option B | Pick Option A When |
| --- | --- | --- | --- |
| CLI parser | `System.CommandLine` 2.0 GA | `Spectre.Console.Cli` | Single-file Native AOT and zero trim warnings matter |
| Process wrapper | `CliWrap` | `System.Diagnostics.Process` | You want safe array escaping, pipes, and async cancellation |
| Periodic execution | `PeriodicTimer` + `NCrontab` | `Quartz.NET` v4 | Single-node in-process schedule with no persistence needed |
| Durable multi-day saga | `Temporal` / `Elsa` / `DurableTask` | `Quartz.NET` cron | Retries, compensation, and state survive days/deploys |
| Build automation | `Cake.Frosting` | `.cake` script | IDE debugging, typed DI, and standard `.csproj` tooling help |
| Tool versioning | `.config/dotnet-tools.json` | Global `dotnet tool -g` | Team reproducibility and deterministic CI builds matter |

## 3. Native AOT & License Watchlist

- **MIT / Apache-2.0 (permissive defaults)**: `System.CommandLine`,
  `Spectre.Console`, `CliWrap`, `Quartz.NET` v4, `NCrontab`, `PolySharp`,
  `SourceLink`, `Cake`, `GitVersion`.
- **BSD-3-Clause**: `Polly` (permissive with attribution notice).
- **Split / Copyleft / Commercial (verify before adoption)**:
  - `Hangfire`: `LGPL-3.0` core / commercial Pro add-ons.
  - `TickerQ`: commercial EULA for `5.x+` above community thresholds.
  - `SixLabors.ImageSharp`: split license (Apache-2.0 / commercial threshold).
  - `Duende IdentityServer`: commercial runtime license above threshold.
- **Native AOT blockers to watch**: `Spectre.Console.Cli` reflection binding
  (`IL2104`/`IL3053`), runtime reflection JSON serializers, `Newtonsoft.Json`
  dynamic paths, and unannotated `MakeGenericType`.

## 4. Cross-Cutting C# Engineering Defaults

1. **Null safety**: Zero unflagged `null!`, `default!`, or `!.` suppressions.
   Use explicit union/result types, `Try*`, `required init`, or `[]`.
2. **Immutability**: Default DTOs and options to `sealed record`,
   `readonly record struct`, `init`, and `IReadOnlyList<T>`.
3. **Zero-copy I/O**: Prefer `ReadOnlySpan<T>`, `ReadOnlyMemory<T>`,
   `ArrayPool<T>.Shared`, and streaming pipelines over `.ToArray()`/`.Substring()`.
4. **Visibility**: Default concrete application types to `internal sealed`;
   reserve `public` for tracked SDK contracts and exported ABI surfaces.
