---
name: dotnet-parsers
description: >-
  Build, select, optimize, and DoS-harden .NET 8-10 text, binary, and template
  parsers across Parlot 2.0 source generation, Pidgin, Superpower, Sprache,
  FParsec, ANTLR4 C# runtime, CSLY, Pegasus/Irony/IronMeta migration,
  SequenceReader/BinaryPrimitives framing, BinarySerializer source-gen,
  FlatBuffers, Kaitai Struct, GeneratedRegex NonBacktracking, C# list patterns,
  and sandboxed Handlebars/DotLiquid/Fluid templates. USE FOR: choosing a parser
  architecture, writing AOT-safe DSLs or protocol decoders, isolating whitespace
  and errors, bounding recursion/decompression/backtracking, or running Fuzz/AST
  hardening. DO NOT USE FOR: System.Text.Json/MemoryPack RPC payloads, Roslyn C#
  syntax analyzers, or general memory-pool tuning.
license: MIT
compatibility: "Targets .NET 8, .NET 9, and .NET 10 (C# 12-14 / F#)."
metadata:
  style: tech
  target-dotnet: "8-10"
  domain: parsers-and-grammars
---

# .NET Parsers, Grammars, Binary Framing & Templates (.NET 8-10)

This collective technology skill carries the engineering knowledge required to
select, implement, optimize, and DoS-harden text parsers, grammar-driven parser
generators, binary wire decoders, abstract token/AST stream matchers, and
sandboxed template engines on `.NET 8`, `.NET 9`, and `.NET 10`.

## Version & Safety Boundary

Target `.NET 8`, `.NET 9`, and `.NET 10` (`C# 12-14` and F# on .NET 8-10).
Every parser exposed to external, network, upload, or user-authored input MUST
enforce explicit byte/char, token, recursion-depth, decompression-output, and
execution-time budgets **before** accepting traffic.

| Family / Library | Upstream TFM Note | Native AOT Posture | Primary Safety Boundary |
| --- | --- | --- | --- |
| `Parlot 2.0` (`Parlot.SourceGenerator`) | `net8.0;net10.0` (Roslyn 5.0+ / SDK 10.0.100+) | `[+]` Zero runtime dep; AOT-ready | `MaxRecursionDepth`, `MaxBufferedCharacters`, `PARLOT016`-`020` build isolation |
| `Pidgin` | Upstream `net7.0` (EOL TFM -- verify host) | `[+]` Core combinators AOT-safe | Pre-scan delimiter depth; restrict `Try(...)` prefixes |
| `Superpower` | `netstandard2.0;net8.0;net10.0` | `[+]` Core token/parser AOT-safe | Cap chars/tokens; forbid `Expression.Compile` (`IntCalc`) |
| `Sprache` | Legacy sample TFMs (`net45`-`net10.0`) | `[ ]` Delegates ok; avoid `Sprache.Calc` | Anchor `.End()`, `Parse.Ref`, depth cap, `XOr` cut |
| `FParsec` | F# on .NET 8-10 | `[ ]` Optimized CLR; test trimming | `notFollowedBy` keyword guard; sparse `attempt`; depth cap |
| `ANTLR4` (`Antlr4.Runtime.Standard`) | Upstream runtime `net5.0` (test host) | `[+]` Generated C# AOT-friendly | `SLL`+`BailErrorStrategy` -> `LL`, bounded listener, pure AST |
| `CSLY` | `netstandard2.0;net8.0` | `[ ]` Reflection builder (test AOT) | Pre-scan indentation; keep grammar actions side-effect-free |
| `Pegasus` / `Irony` / `IronMeta` | Legacy / EOL (`IronMeta` `net5.0`) | `[-]` Maintenance/study only | Unbounded `CacheKey` / `memo_table` RAM; SR/RR conflicts |
| `SequenceReader` + `BinaryPrimitives` | Built-in BCL (`net8.0-10.0`) | `[+]` Zero-alloc, fully AOT-safe | `checked` `long` math; `0 <= len <= maxBody` before slicing |
| `BinarySerializer` + `SourceGeneration` | `netstandard2.0;net10.0` (`>=10.2.0`) | `[+]` `GeneratedTypeRegistry` + `BSG001` | Wrap streams with byte cap; explicit endianness |
| `FlatBuffers` (`.fbs`) | `netstandard2.0/2.1;net8.0` | `[+]` Zero-copy vtable access | Mandatory `Verifier`; guard union-vector stride bug (L753) |
| `Kaitai Struct` (`.ksy`) | Runtime `netstandard2.0` | `[ ]` Offline forensics; test AOT | Per-file `meta.license`; replace `ProcessZlib` (L680-L708) |
| `GeneratedRegex` + List Patterns | Built-in BCL (`net8.0-10.0`) | `[+]` Guaranteed `O(n)`, AOT-safe | `RegexOptions.NonBacktracking` + explicit input length cap |
| `Handlebars.Net` / `DotLiquid` / `Fluid` | `.NET 8-10` compatible | `[ ]` `Fluid` AOT-friendlier; test others | Disable arbitrary reflection, file-system includes, and raw HTML |

## How to Use This Skill

1. Confirm target TFM (`.NET 8/9/10`), Native AOT requirement, trust boundary
   (internal vs untrusted external input), and polyglot needs.
2. Start with [00_baseline_library_selection_matrix.md](references/00_baseline_library_selection_matrix.md)
   if the parser technology is not yet chosen.
3. Open **only the 1-2 capability reference files** matching your task from the
   **Capability Index** below. Do not bulk-read every reference.
4. For end-to-end idiomatic C# feature wiring, inspect the matching folder under
   `examples/`.
5. Before declaring any parser change complete, walk the **Pre-Flight Checklist**.

## Mental Model -- Six Invariants You Must Hold

1. **Bound untrusted input before parsing, not after.** Reject oversized byte,
   char, line, token, and compressed payloads at the entry point. Cooperative
   `CancellationToken` checks complement, never replace, hard memory/CPU caps.
2. **Separate syntax from semantics.** Grammar actions, combinator `Then`/`Select`
   callbacks, and ANTLR visitors emit **immutable pure AST records** (`sealed record`,
   `readonly record struct`, `ImmutableArray<T>`). Execute arithmetic, I/O,
   authorization, and symbol lookup in a separate bounded pass.
3. **Never ship runtime IL compilation on AOT or untrusted paths.** Ban
   `Expression.Compile` (such as `Sprache.Calc`, `Parlot 1.x`, or `Superpower`
   `IntCalc`) and `Reflection.Emit` inside request-scoped parsing.
4. **Make backtracking and recursion explicitly finite.** Left-factor shared
   prefixes, restrict `Try(...)` / `attempt` to fixed minimal prefixes, use
   `XOr` / `.Commit()` once committed, use iterative Pratt loops for operator
   precedence, and guard recursion with both `maxDepth` and
   `RuntimeHelpers.EnsureSufficientExecutionStack()`.
5. **Treat binary lengths and compression ratios as hostile.** Validate
   `0 <= bodyLength <= maxBodyLength` with `checked` `long` math before slicing
   `ReadOnlySequence<byte>`, cap every `ZLibStream` / `DeflateStream` read loop
   by cumulative output bytes, and run `FlatBuffers` `Verifier` before reading.
6. **Own your diagnostics and visibility.** Strip default console error
   listeners, cap collected error counts, redact raw untrusted input excerpts
   at API boundaries, keep internal parser types `internal sealed` / `internal static`,
   and avoid unflagged `null!`/`default!`/`!.`.

## Capability Index

Reference filenames are grouped by prefix: `00_baseline`, `01_combinators`,
`02_sprache`, `03_generators`, `04_binary`, `05_templates`/`05_regex`,
`06_security`, and `07_architecture`/`07_style`.

- [00_baseline_library_selection_matrix.md](references/00_baseline_library_selection_matrix.md): Side-by-side matrix comparing `Parlot 2.0`, `Pidgin`, `Superpower`, `Sprache`, `FParsec`, `ANTLR4`, `CSLY`, `Pegasus`/`Irony`/`IronMeta`, `SequenceReader`, `BinarySerializer`, `FlatBuffers`, `Kaitai Struct`, `[GeneratedRegex]`, list patterns, and template engines.
- [01_combinators_parlot_aot.md](references/01_combinators_parlot_aot.md): `Parlot 2.0` `Parlot.SourceGenerator`, `[GenerateParser(nameof(TryParse))]`, `.parlot.cs` `AdditionalFiles`, zero-runtime-dep contract, `PARLOT016`-`020` `[IncludeFiles]` limits, and compiler-host threat model.
- [01_combinators_parlot_streaming_and_analysis.md](references/01_combinators_parlot_streaming_and_analysis.md): `ParseManyAsync`, `StreamParseOptions.MaxBufferedCharacters`, `.Commit()`, keyword lookup dispatch, `GrammarAnalyzer.Analyze`, and `Cursor` compacting guards.
- [01_combinators_pidgin_and_superpower.md](references/01_combinators_pidgin_and_superpower.md): `Pidgin` `Rec`, `ExpressionParser.Build`, `Parser<TToken, T>`, `Try` hygiene, `net7.0` EOL note; `Superpower` `TokenizerBuilder`, `requireDelimiters: true`, `TokenListParser`, diagnostics, and `IntCalc` warning.
- [01_combinators_fsharp_fparsec.md](references/01_combinators_fsharp_fparsec.md): `FParsec` `createParserForwardedToRef`, `OperatorPrecedenceParser`, `notFollowedBy` keyword guard, `attempt` backtracking hygiene, user-state indentation threading, `runParserOnStream`, and C# `Result<T, string>` interop.
- [02_sprache_core_linq_and_precedence.md](references/02_sprache_core_linq_and_precedence.md): `Sprache` `Parser<T>`, LINQ `SelectMany`/`Where`, `Parse.Ref` cyclic rules, left-recursion rewrite, and `ChainOperator`/`ChainRightOperator`/`XChainOperator` precedence.
- [02_sprache_whitespace_context_and_targets.md](references/02_sprache_whitespace_context_and_targets.md): `Token` vs `Text` boundary hygiene, `CommentParser`/`Commented`, `XOr` cut vs `Or`, `.End()`, `ContinueMany`, `IPositionAware<T>`, and AST vs direct objects vs `System.Linq.Expression`.
- [03_generators_antlr4_csharp.md](references/03_generators_antlr4_csharp.md): `ANTLR4` `ALL(*)`, two-stage `PredictionMode.SLL` (`BailErrorStrategy`) to `LL` fallback, `IAntlrErrorListener`, pure visitors vs listeners, target-agnostic predicates, DFA cache hygiene, and BSD-3 attribution.
- [03_generators_csly_pegasus_irony.md](references/03_generators_csly_pegasus_irony.md): `CSLY` `[Lexeme]`/`[Operation]` Pratt/`IndentationAWare`/`[TokenCallback]`, `Pegasus` `.peg`/`CacheKey` GC bloat, `Irony` `LALR(1)` SR/RR conflict gate, `IronMeta` EOL `net5.0`/`memo_table`, and legacy migration playbook.
- [04_binary_span_kaitai_flatbuffers.md](references/04_binary_span_kaitai_flatbuffers.md): `BinaryPrimitives`, `ReadOnlySequence<byte>`, `SequenceReader<byte>`, `Kaitai Struct` 194-`.ksy` catalog with per-file `meta.license` check, and `FlatBuffers` `.fbs`/`FlatBufferBuilder`/`Verifier` plus L753 union-vector stride bug.
- [04_binary_source_gen_and_framing.md](references/04_binary_source_gen_and_framing.md): `BinarySerializer` v10.2.x S1-S12 smoke scenarios, `BinarySerializer.SourceGeneration` `GeneratedTypeRegistry`, `BSG001` version alignment, `IsAotCompatible`, length-prefixed framing bounds, and `BoundedStream`.
- [05_templates_handlebars_and_liquid.md](references/05_templates_handlebars_and_liquid.md): `Handlebars.Net` isolated `Handlebars.Create()` environments and `WriteSafeString` vs `Write`, `DotLiquid` `Drop`/`RegisterSafeType`/`DefaultMaxIterations`, `Fluid` sandboxing, disabling arbitrary reflection and file-system includes.
- [05_regex_and_object_stream_patterns.md](references/05_regex_and_object_stream_patterns.md): `[GeneratedRegex]` with `RegexOptions.NonBacktracking`, `EnumerateMatches`, C# list/property patterns over bounded token spans, `BoundedObjectCursor<T>`, and multi-pass `Parse -> IR -> Validate -> Emit`.
- [06_security_dos_bounds_and_antipatterns.md](references/06_security_dos_bounds_and_antipatterns.md): `MaxRecursionDepth` and `EnsureSufficientExecutionStack`, ReDoS, nested `Try`, zip/expansion bombs via chunked `ZLibStream`, `BoundedStream`, `checked` overflow math, `Expression.Compile`, `CSLY` factorial DoS, and Bad->Good diffs.
- [07_architecture_decisions_and_diagnostics.md](references/07_architecture_decisions_and_diagnostics.md): Socratic grammar/runtime ADR intake, MADR + EARS DoS template, 6-phase delivery stop-gates, failure-mode diagnostics, and `SharpFuzz`/`FsCheck` property and fuzz test checklist.
- [07_style_and_hardening_checklist.md](references/07_style_and_hardening_checklist.md): RFC 2119 normative style rules, zero-copy/immutability/null-free C# 12-14 hygiene, positive replacement table, and Pass 2 verification checklist.

## Pre-Flight Checklist

Verify every applicable item before finishing a parser task:

- [ ] Target TFM is strictly `.NET 8`, `.NET 9`, or `.NET 10` (EOL upstream TFMs noted).
- [ ] Hard limits enforced pre-parse: `maxInputBytes`/`maxInputChars`, `maxTokens`, `maxLines`, `maxDepth`, and `CancellationToken`.
- [ ] Root text parsers anchor end-of-input (`.Eof()`, `.End()`, `.Before(End)`, `.AtEnd()`).
- [ ] Zero runtime `Expression.Compile`, `Reflection.Emit`, or ambient reflection inside request/untrusted parsing paths.
- [ ] Streaming `Parlot` calls set `StreamParseOptions.MaxBufferedCharacters` explicitly (never `int.MaxValue`).
- [ ] Recursive parsers guard depth with `maxDepth` plus `RuntimeHelpers.EnsureSufficientExecutionStack()` (or `Parlot` `MaxRecursionDepth`).
- [ ] Grammar actions and visitors emit immutable pure ASTs (`sealed record`, `readonly record struct`) with zero side effects or unbounded math.
- [ ] Flat regexes use `[GeneratedRegex(..., RegexOptions.NonBacktracking | RegexOptions.CultureInvariant)]`.
- [ ] Binary length prefixes verify `0 <= bodyLength <= maxBodyLength` with `checked` `long` math before slicing.
- [ ] Every decompression path uses a chunked `ZLibStream`/`DeflateStream` loop capped at `maxOutputBytes` (never `CopyTo(MemoryStream)`).
- [ ] Untrusted `FlatBuffers` payloads pass `Verifier.VerifyBuffer` with `MaxDepth`/`MaxTables` and a union-vector regression test.
- [ ] `BinarySerializer` and `BinarySerializer.SourceGeneration` match at `>= 10.2.0` with `BSG001;IL2026;IL3050` as errors for AOT builds.
- [ ] Template engines disable arbitrary reflection, restrict file-system loaders, cap iterations/output size, and isolate environments.
- [ ] Error listeners are bounded, default console listeners are stripped, and untrusted input excerpts are redacted from public errors.
- [ ] Internal helpers default to `internal sealed` / `internal static`; zero unflagged `null!`/`default!`/`!.`.
- [ ] Adversarial tests cover truncation, `int.MaxValue` wraparound, deep nesting, zip bombs, ReDoS, and `SharpFuzz`/`FsCheck` round-trips.

## Common Task Playbooks

Short decision sketches showing which references and examples to pair together:

- **Greenfield AOT Expression / Config DSL**: Read `01_combinators_parlot_aot.md`,
  inspect `examples/parlot_aot_expression/`, add `[GenerateParser(nameof(TryParse), MaxRecursionDepth = n)]`
  in a `.parlot.cs` `AdditionalFile`, enforce `MaxInputChars` + `CancellationToken`,
  and evaluate the emitted `sealed record` AST separately with `checked` math.
- **High-Volume Streaming NDJSON / Log Reader**: Pair
  `01_combinators_parlot_streaming_and_analysis.md` with `06_security_dos_bounds_and_antipatterns.md`.
  Set `StreamParseOptions.MaxBufferedCharacters` explicitly, call `.Commit()`
  after discriminating keywords, and run `GrammarAnalyzer.Analyze` in CI tests.
- **User-Facing Query / Filter DSL (Friendly Errors)**: Read
  `01_combinators_pidgin_and_superpower.md` and `examples/superpower_two_stage/`.
  Tokenize with `requireDelimiters: true` on keywords, cap input chars and token
  counts, anchor with `.AtEnd()`, and redact raw excerpts across trust boundaries.
- **Maintaining an Existing `Sprache` DSL**: Load `02_sprache_core_linq_and_precedence.md`
  and `02_sprache_whitespace_context_and_targets.md`, then check
  `examples/sprache_context_dsl/`. Wrap cycles in `Parse.Ref`, isolate `.Token()`
  to outer boundaries, switch deterministic choices to `.XOr(...)`, anchor with
  `.End()`, and pre-scan nesting depth.
- **Multi-Language Formal Grammar (`.g4`)**: Read `03_generators_antlr4_csharp.md`
  and `examples/antlr4_visitor_safe/`. Strip default console listeners, run
  `PredictionMode.SLL` with `BailErrorStrategy` before `LL` fallback, keep `.g4`
  rules free of embedded C# actions, and build immutable ASTs via a depth- and
  node-bounded visitor.
- **Live TCP / Pipe Binary Protocol**: Read `04_binary_span_kaitai_flatbuffers.md`
  and `examples/binary_framed_packet/`. Decode headers via `SequenceReader<byte>`
  and `BinaryPrimitives` with explicit endianness, validate `0 <= bodyLength <= maxBody`
  using `checked` `long` math, and decompress chunks through bounded `ZLibStream`.
- **Declarative AOT Binary DTOs**: Read `04_binary_source_gen_and_framing.md`.
  Pin `BinarySerializer` and `BinarySerializer.SourceGeneration` identically at
  `>= 10.2.0`, promote `BSG001;IL2026;IL3050` to errors, wrap untrusted streams
  with `BoundedReadStream`, and execute S1-S12 golden vectors under `-p:PublishAot=true`.
- **User-Authored Templates**: Read `05_templates_handlebars_and_liquid.md`.
  Prefer `Fluid` (or `DotLiquid` with `Drop` allowlists), disable file-system
  loaders, cap loop iterations and rendered output size, and isolate
  `Handlebars.Create()` instances with `Write(...)` escaping by default.

## Conventions Used Across This Skill

- **"AST"** = immutable Abstract Syntax Tree (`sealed record`, `readonly record struct`,
  `ImmutableArray<T>`) emitted with zero side effects during parsing.
- **"AOT"** = `.NET 8-10` Native AOT (`<PublishAot>true</PublishAot>` /
  `<IsAotCompatible>true</IsAotCompatible>`).
- **Visibility & Null Safety**: Parser helpers default to `internal sealed` or
  `internal static` (`public` only for exported library APIs). Return
  `Try*(out ...)`, `Result<T, E>`, or `string.Empty` rather than unflagged
  `null!`, `default!`, or `!.`.
- **Span-First Decoding**: Slice `ReadOnlySpan<T>`, `ReadOnlySequence<byte>`,
  and `SequenceReader<byte>` instead of calling `.Substring()` or `.ToArray()`.
- **Evidence Standard**: Upstream APIs, analyzer codes (`PARLOT016`-`020`,
  `BSG001`), line-level defects (`FlatBufferVerify.cs` L753, `KaitaiStream.cs`
  L680-L708), and TFM notes reflect inspected upstream releases. Re-verify
  exact signatures and patches against your pinned NuGet package versions.

## Where to Look Inside This Skill

- `references/` -- capability-indexed deep dives (`00_`..`07_`). Load only the 1-2 files matching your task.
- `examples/README.md` -- map of the 5 original `.NET 8-10` feature skeletons:
  - `examples/parlot_aot_expression/` -- zero-copy `Parlot 2.0` `[GenerateParser]` + `MaxRecursionDepth` + `.parlot.cs` split.
  - `examples/sprache_context_dsl/` -- anchored `.End()`, `Parse.Ref`, `Token`/`Commented`, `XOr`, immutable AST builder.
  - `examples/superpower_two_stage/` -- `TokenizerBuilder` enum + `TokenListParser` + span diagnostics + char/token caps.
  - `examples/antlr4_visitor_safe/` -- `Expr.g4`, `BailErrorStrategy`, `BoundedErrorListener`, two-stage `SLL->LL`, depth-capped visitor.
  - `examples/binary_framed_packet/` -- `BinaryPrimitives` + `ReadOnlySequence<byte>` + `MaxFrameSize` guard + bounded `ZLibStream`.
