# ADR-NNN: F# .NET <= 10 Architecture & C# Interop Boundary

- **Status**: Proposed (awaiting user sign-off)
- **Target Framework**: `.NET 8` | `.NET 9` | `.NET 10` (F# `8` | `9` | `10`)
- **Scope**: CE Error Model | HTTP Pipeline | `.fsi` Encapsulation | C# Interop

## Context & Decision Drivers

- Primary workload (ASP.NET Core API / worker / library / CLI): `[fill]`
- C# interop consumers (internal only / external NuGet SDK): `[fill]`
- Hot-path allocation / numeric-unit sensitivity: `[fill]`
- Team familiarity with Giraffe / Falco vs. C# Minimal APIs: `[fill]`

## Considered Options

1. `Async/Error CE: taskResult {} vs. asyncResult {} | validation {} vs. ResultCE`
2. `HTTP: Giraffe >=> pipeline vs. Falco HttpContext -> Task vs. C# Minimal APIs calling F# core`
3. `Encapsulation: .fsi signature files vs. explicit internal + [<Extension>] facade`

## Decision & Trade-Offs

- **Chosen Stack**: `[options]`
- **Why Not Alternatives**: `[1-2 concise sentences]`
- **Accepted Downsides**: `[trade-off]`

## Requirements (EARS + RFC 2119)

- **REQ-01 (Ubiquitous)**: Projects MUST target `.NET 8/9/10` with `WarningLevel=5`, `TreatWarningsAsErrors=true`, `<WarnOn>FS0052</WarnOn>`, and zero `Unchecked.defaultof<'T>` outside immediate `byref`/`out` wrappers.
- **REQ-02 (Ubiquitous)**: Non-exported modules and helpers MUST be encapsulated via `.fsi` signature files or explicit `internal` visibility.
- **REQ-03 (Where)**: WHERE external null values enter F# code, the boundary MUST convert them via `Option.ofNull` / `ValueOption.ofNull` under strict F# 9/10 nullness (`T | null`).
- **REQ-04 (Ubiquitous)**: Domain quantities requiring dimensional or format safety SHOULD use `[<Measure>]` or `[<Struct>]` single-case DUs.

## Sign-Off Gate

- [ ] User confirmed CE model (`taskResult` vs. `asyncResult` + `validation`).
- [ ] User confirmed HTTP pipeline choice (Giraffe, Falco, or C# Minimal APIs).
- [ ] User confirmed `.fsi`/visibility policy and C# interop facade.
- [ ] Ready to hand off to implementation and independent read-only review.
