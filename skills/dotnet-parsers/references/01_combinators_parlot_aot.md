# 01 - Parlot 2.0 Source Generation, Native AOT & Threat Model

`Parlot.SourceGenerator` (v2.x) compiles a build-only Fluent grammar inside the
Roslyn compiler host into direct partial C# parsing methods. The consuming
assembly needs **zero runtime reference to `Parlot`**, making it a premier
choice for Native AOT (`PublishAot=true`) and trimmed single-file deployments.

## Contents

- [1. Toolchain & Project Wiring](#1-toolchain--project-wiring)
- [2. Entry-Point Contract (`.cs` + `.parlot.cs`)](#2-entry-point-contract-cs--parlotcs)
- [3. Parse Behavior & Built-In Safeguards](#3-parse-behavior--built-in-safeguards)
- [4. Compiler-Host Threat Model & `PARLOT016`-`020`](#4-compiler-host-threat-model--parlot016-020)
- [5. Operational Checklist](#5-operational-checklist)

## 1. Toolchain & Project Wiring

- **Compiler Host**: Requires Roslyn 5.0+ (minimum **.NET SDK 10.0.100**), even
  when the consuming target framework is `net8.0`, `net10.0`, or `netstandard2.0`.
- **Language Version**: `<LangVersion>10</LangVersion>` or later (C# 11+ unlocks
  generic math fast paths for `Number<T>`, `Int128`, `Half`, etc. on `.NET 8+`).
- **Package**: Reference the analyzer-only `Parlot.SourceGenerator` package with
  `PrivateAssets="all"`. Its build props/targets automatically exclude
  `**/*.parlot.cs` from `Compile` and supply them as `AdditionalFiles`.

```xml
<PropertyGroup>
  <TargetFramework>net10.0</TargetFramework>
  <LangVersion>12</LangVersion>
  <PublishAot>true</PublishAot>
</PropertyGroup>
<ItemGroup>
  <PackageReference Include="Parlot.SourceGenerator"
                    Version="2.0.0-preview"
                    PrivateAssets="all" />
</ItemGroup>
```

> Confirm the current stable/preview NuGet version before pinning. For downlevel
> `netstandard2.0`/`net472` libraries, add an explicit `System.Memory` reference
> without `PrivateAssets="all"`.

## 2. Entry-Point Contract (`.cs` + `.parlot.cs`)

Declare the application-facing `static partial bool TryParse` method in a regular
`.cs` file, and pair it with a `[GenerateParser(nameof(TryParse))]` factory in a
build-only `*.parlot.cs` file inside the same top-level non-generic partial class.

Rules for the factory and entry point:
- Input comes first: `string` or `System.IO.TextReader` (or both overloads).
- Optional by-value configuration parameters follow in matching type and order.
- Optional by-value `CancellationToken` may appear right before `out T value`.
- Never expose `TextSpan`, `Option<T>`, `ParseContext`, or `ParseResult<T>` in
  the entry-point signature -- convert to BCL or application-owned types inside
  the grammar (`Then(static span => span.ToString())`).
- Always append `.Eof()` on root grammars so trailing garbage fails.

```csharp
// ConfigParser.cs (compiled into consuming assembly)
internal sealed record ConfigEntry(string Key, string Value);

internal static partial class ConfigParser
{
    public static partial bool TryParse(
        string input,
        CancellationToken cancellationToken,
        out IReadOnlyList<ConfigEntry> entries);
}
```

```csharp
// ConfigParser.parlot.cs (build-only AdditionalFile, excluded from Compile)
using Parlot.Fluent;
using Parlot.SourceGenerator;
using static Parlot.Fluent.Parsers;

internal static partial class ConfigParser
{
    [GenerateParser(nameof(TryParse), MaxRecursionDepth = 64)]
    private static Parser<IReadOnlyList<ConfigEntry>> Build()
    {
        var key = Terms.Identifier().Then(static s => s.ToString());
        var val = Terms.NonWhiteSpace().Then(static s => s.ToString());
        var pair = key.AndSkip(Terms.Char('=')).And(val)
            .Then(static p => new ConfigEntry(p.Item1, p.Item2));

        return ZeroOrMany(pair).Eof();
    }
}
```

> At runtime, no `Parser<T>` object graph or closure is constructed. Do **not**
> rely on `Parlot 1.x` runtime `.Compile()` (`Expression.Compile`) in AOT apps.

## 3. Parse Behavior & Built-In Safeguards

- **Success / Mismatch**: Returns `true` and assigns `value` on match; returns
  `false` and assigns `default` on mismatch (`Error`/`ElseError` convert to
  `false` on direct entry points, or populate an opt-in diagnostics overload).
- **Cancellation**: Throws `OperationCanceledException`; not swallowed as syntax
  mismatch.
- **Left Recursion**: A `Deferred` rule re-entered at the same cursor offset
  fails cleanly instead of overflowing the stack.
- **Recursion Cap**: `Deferred`/`Recursive` check thread stack automatically;
  `[GenerateParser(nameof(TryParse), MaxRecursionDepth = n)]` adds a
  deterministic stack-independent cap. When exceeded, the whole parse fails
  without backtracking into sibling choice branches.
- **Operator Tables**: `Operators()` compiles to a single precedence-climbing
  loop with flat unary prefix loops (no per-operator stack growth).
- **Keyword & Prefix Lookup**: Bounded ordinal ASCII keyword choices (8-256
  literals, <= 64 chars each) specialize to length/discriminator jump tables;
  ordinal `Text` choices emit packed prefix dispatch preserving **first-match**
  (not longest-match) semantics.

## 4. Compiler-Host Threat Model & `PARLOT016`-`020`

`[GenerateParser]` executes factory code **inside `csc` / the Roslyn compiler
host at build time** with full process filesystem, environment, and network
privileges. `[IncludeGenerators]` goes further by loading and executing selected
analyzer assemblies before emitting the temporary compilation.

| Feature | Boundary | Required Control |
| --- | --- | --- |
| `[GenerateParser]` | Executes factory + callees inside compiler host | Review factories as executable build code |
| `[IncludeGenerators]` | Loads external analyzer assemblies at build time | Pin versions; forbid untrusted feeds |
| `[IncludeFiles]` | Includes `.cs` sources into temp compilation | Explicit narrow paths (`Ast/Nodes.cs`), never `**/*.cs` |

Enforced `[IncludeFiles]` containment caps (violations emit `PARLOT016`-`020`
referencing entry **index** without leaking resolved paths):
- No absolute paths, no `..` escaping MSBuild project root, no symlinks.
- `.cs` extension only; max **256 files**; max **1 MiB** per file; max **8 MiB**
  total content; max **10,000** traversed directory entries.

## 5. Operational Checklist

- `[+]` Reject oversized strings/streams **before** calling `TryParse`.
- `[+]` Set `MaxRecursionDepth` and pass a `CancellationToken` deadline.
- `[+]` Build untrusted repositories only in disposable, secret-free workers
  with read-only caches and restricted outbound network.
- `[+]` Redact raw input, file paths, and compiler text from public API errors.
- `[+]` Prefer `static` lambdas in `Then(...)` to eliminate closure allocations.
