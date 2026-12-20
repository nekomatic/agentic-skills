# Examples

Original `.NET 8-10` feature skeletons showing how the patterns from
`references/` wire together cleanly. Each folder is a **focused set of source
files** -- not a buildable solution or project (no `.sln`, `bin/`, or `obj/`).
Add the matching NuGet packages (`Parlot.SourceGenerator`, `Sprache`,
`Superpower`, or `Antlr4.Runtime.Standard`) and pin versions in your own
host project before compiling.

| Folder | Pairs with reference | Key Pattern Demonstrated |
| --- | --- | --- |
| `parlot_aot_expression/` | `references/01_combinators_parlot_aot.md` | `Parlot 2.0` `[GenerateParser(nameof(TryParse), MaxRecursionDepth = 32)]` split across `.cs` + `.parlot.cs`, `.Eof()`, immutable AST, depth-capped `checked` evaluator |
| `sprache_context_dsl/` | `references/02_sprache_core_linq_and_precedence.md`, `references/02_sprache_whitespace_context_and_targets.md` | Anchored `.End()`, `Parse.Ref` cyclic rule, `Token` vs `Text` isolation, `CommentParser`/`Commented`, `XOr` cut, keyword guard, `SelectMany` matched-tag context |
| `superpower_two_stage/` | `references/01_combinators_pidgin_and_superpower.md` | `TokenizerBuilder` enum with `requireDelimiters: true`, `TokenListParser` with `.AtEnd()`, char/token caps, positional span diagnostics |
| `antlr4_visitor_safe/` | `references/03_generators_antlr4_csharp.md` | Pure labeled `.g4` grammar, two-stage `SLL` (`BailErrorStrategy`) -> `LL`, `BoundedErrorListener`, depth- and node-capped visitor |
| `binary_framed_packet/` | `references/04_binary_span_kaitai_flatbuffers.md`, `references/06_security_dos_bounds_and_antipatterns.md` | `BinaryPrimitives` + `ReadOnlySequence<byte>` + `SequenceReader<byte>`, `checked` `long` math, `MaxFrameSize` guard, chunked `ZLibStream` decompressor |

All examples use `internal sealed` / `internal static` defaults, immutable
`sealed record` / `readonly record struct` nodes, zero unflagged
`null!`/`default!`/`!.`, and explicit untrusted-input bounds. Do not treat
these partial skeletons as compiled or tested without building them inside a
host `.NET 8-10` project.
