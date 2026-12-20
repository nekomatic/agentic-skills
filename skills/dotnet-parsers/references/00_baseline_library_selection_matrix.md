# 00 - Baseline Library Selection Matrix (.NET 8-10)

Select the narrowest parser family that matches your grammar complexity,
Native AOT constraint, diagnostics bar, polyglot requirement, and
untrusted-input threat model.

## Contents

- [1. Text Parsers & Combinators](#1-text-parsers--combinators)
- [2. Parser Generators & Legacy Migration Targets](#2-parser-generators--legacy-migration-targets)
- [3. Binary Formats & Wire Framing](#3-binary-formats--wire-framing)
- [4. Template Engines](#4-template-engines)
- [5. Quick Decision Rules](#5-quick-decision-rules)

## 1. Text Parsers & Combinators

| Library / Approach | Grammar Class | Left Recursion | Worst-Case Time | AOT Posture | Upstream TFM / License | Best Fit |
| --- | --- | --- | --- | --- | --- | --- |
| `[GeneratedRegex]` (`NonBacktracking`) | Regular (flat tokens) | N/A | `O(n)` guaranteed | `[+]` Built-in | BCL (`net8.0-10.0`) | Slugs, log lines, headers, flat tokens |
| C# 11-14 List Patterns | Fixed/bounded token slice | N/A | `O(n)` | `[+]` Built-in | BCL (`net8.0-10.0`) | Shallow command tuples (`<= 16` tokens) |
| Hand-written RD + Pratt | `LL(k)` + operators | Iterative Pratt | `O(n)` | `[+]` Zero deps | App code | Tight custom DSLs, max control, zero deps |
| `Parlot 2.0` (`[GenerateParser]`) | `LL` / PEG + `Operators()` | Guarded fail + Pratt | `O(n)` w/o deep retry | `[+]` Zero runtime dep | `net8.0;net10.0`, BSD-3 | High-throughput AOT DSLs, `TextReader` streaming |
| `Pidgin` | `LL` / PEG (any `TToken`) | Avoid / factor | `O(n)` w/o nested `Try` | `[+]` Core AOT-safe | `net7.0` (EOL note), MIT | Concise functional combinators, `byte`/token streams |
| `Superpower` | 2-stage Lexer + `LL` | Avoid / factor | `O(n)` w/o nested `Try` | `[+]` Avoid `IntCalc` | `netstandard2.0;net8.0;net10.0`, Apache-2.0 | Human-readable error diagnostics, query filters |
| `Sprache` | Top-down LINQ monadic | Rewrite to `Aggregate` | Backtracking on `Or` | `[ ]` Avoid `Sprache.Calc` | Legacy samples (`net45`-`net10.0`), MIT | Maintaining existing DSLs (e.g., template tags), context binding |
| `FParsec` | Optimized F# combinators | Avoid / `OPP` | Backtracking on `attempt` | `[ ]` Test trimming | F# on .NET 8-10, BSD | Complex F# grammars, user-state indentation, rich errors |

## 2. Parser Generators & Legacy Migration Targets

| Library / Approach | Grammar Class | Left Recursion | Key Operational Risk | AOT Posture | Upstream Status / License | Best Fit |
| --- | --- | --- | --- | --- | --- | --- |
| `ANTLR4` (`Antlr4.Runtime.Standard`) | `ALL(*)` + direct left-rec | Supported | Worst-case poly (use `SLL->LL`), Java build step, DFA cache | `[+]` Generated C# AOT-friendly | Active (runtime `net5.0`), BSD-3 | Multi-language `.g4` specs (SQL, full languages) |
| `CSLY` | `LL(1)` EBNF + Pratt | Checked statically | Reflection `ParserBuilder` startup; pure actions required | `[ ]` Verify AOT/trimming | Active (`net8.0`), MIT | C#-embedded medium DSLs, `IndentationAWare` blocks |
| `Pegasus` | Packrat PEG (`.peg`) | Avoid | Unbounded `CacheKey` heap table (`O(R * N)` RAM) | `[ ]` Legacy maintenance | Low maintenance (`netcoreapp2.0`), MIT | Maintaining legacy `.peg`; migrate to `Parlot 2.0` |
| `Irony` | Reflection `LALR(1)` | Supported | Silent SR/RR conflict resolution, startup table build | `[-]` Reflection-heavy | Low maintenance (`netstandard2.0;net8.0`), MIT | Maintaining legacy `LALR(1)`; migrate to `ANTLR4`/`CSLY` |
| `IronMeta` | OMeta generic `TInput` | Memoized | EOL `net5.0`, unbounded 3-level `memo_table` OOM | `[-]` Offline study only | Inactive (`net5.0`), BSD-3 | Offline study of object-graph / IR rewriting |

## 3. Binary Formats & Wire Framing

| Library / Approach | Primary Strength | Live Sockets? | Schema Polyglot? | Key Security Gotcha | AOT Posture |
| --- | --- | --- | --- | --- | --- |
| `SequenceReader<byte>` + `BinaryPrimitives` | Zero-copy pipe/TCP framing | `[+]` Yes | Manual | Unchecked `header + bodyLength` wraparound | `[+]` Built-in |
| `BinarySerializer` + `SourceGeneration` | Declarative DTOs, bitfields, TLV | `[+]` With bounded stream | C# only | `BSG001` skew (< `10.2.0`); huge `FieldLength` alloc | `[+]` `IsAotCompatible` |
| `FlatBuffers` (`.fbs`) | Zero-copy random access IPC | `[+]` Size-prefixed | 15+ languages | Unverified bytes; L753 union-vector stride-4 bug | `[+]` Generated C# |
| `Kaitai Struct` (`.ksy`) | 194 standard file-format specs | `[-]` Offline files | 12+ languages | `ProcessZlib` bomb (L680-L708); per-file `meta.license` | `[ ]` Test `netstandard2.0` |

## 4. Template Engines

| Engine | Syntax Origin | Sandboxed by Default? | Compiled Delegates? | AOT Posture | Security Note |
| --- | --- | --- | --- | --- | --- |
| `Handlebars.Net` | Handlebars / Mustache | `[-]` No | `[+]` Yes | `[ ]` Verify trimming | Use `Handlebars.Create()`; avoid raw HTML & arbitrary helper reflection |
| `DotLiquid` | Shopify Liquid | `[+]` Yes (`Drop`/safe types) | `[-]` AST walk | `[ ]` Reflection conventions | Set `DefaultMaxIterations`; restrict `FileSystem` loader |
| `Fluid` | Shopify Liquid (modern) | `[+]` Yes (`MemberAccessStrategy`) | `[ ]` Cached AST (`Parlot`-based) | `[+]` Stronger modern fit | Default allowlist blocks arbitrary CLR reflection; disable file provider |

## 5. Quick Decision Rules

- **Flat lexical validation (no nesting)** -> `[GeneratedRegex]` with `RegexOptions.NonBacktracking`.
- **Small bounded command/token slice** -> C# list patterns on `ReadOnlySpan<T>`.
- **Greenfield `.NET 8-10` high-throughput / Native AOT text DSL** -> `Parlot 2.0` `[GenerateParser]` or hand-written RD + Pratt.
- **User-facing query/filter DSL prioritizing friendly syntax errors** -> `Superpower` two-stage tokenizer + parser.
- **Existing `Sprache` DSL maintenance** -> Keep `Sprache` with `.End()`, `Parse.Ref`, `XOr`, and depth guards; migrate hot AOT paths to `Parlot 2.0`.
- **F# codebase with complex grammars or indentation sensitivity** -> `FParsec` (`OperatorPrecedenceParser`, `Result<T, string>` facade for C#).
- **Complex multi-language language/SQL grammar** -> `ANTLR4` two-stage `SLL` (`BailErrorStrategy`) -> `LL` fallback.
- **Live TCP/IPC binary protocol** -> `SequenceReader<byte>` + `BinaryPrimitives` with `checked` `long` math.
- **Standard media/executable/archive forensics** -> `Kaitai Struct` offline only (never live sockets or unpatched `ProcessZlib`).
- **Untrusted user-authored templates** -> `Fluid` or `DotLiquid` with strict allowlists, iteration caps, and disabled file-system access.
