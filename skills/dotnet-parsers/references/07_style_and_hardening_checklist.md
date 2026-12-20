# 07 - Normative Style Rules & Pass 2 Hardening Checklist

Use this rulebook during code reviews and Pass 2 hardening of `.NET 8-10` text,
binary, AST, and template parsers.

## 1. Normative Rules (`RFC 2119`)

1. Flat lexical matching **MUST** use `[GeneratedRegex]` with
   `RegexOptions.NonBacktracking` and `RegexOptions.CultureInvariant` (plus an
   explicit input length cap).
2. AOT hot-path text parsers **SHOULD** use `Parlot 2.0` `[GenerateParser]` or
   hand-written recursive-descent / iterative Pratt loops.
3. Untrusted or AOT parsing paths **MUST NOT** call runtime
   `Expression.Compile`, `Reflection.Emit`, or ambient method reflection.
4. Recursive parsers and AST visitors **MUST** enforce an explicit `maxDepth`
   counter AND invoke `RuntimeHelpers.EnsureSufficientExecutionStack()`.
5. Streaming `Parlot` parsers **MUST** set `StreamParseOptions.MaxBufferedCharacters`
   explicitly below `int.MaxValue`.
6. Combinators **MUST** restrict `Try(...)` / `attempt` to minimal fixed-length
   prefixes and left-factor shared prefixes.
7. Root text parsers **MUST** anchor end-of-input (`.Eof()`, `.End()`,
   `.Before(End)`, `.AtEnd()`, `.>> eof`).
8. Grammar actions **MUST** emit immutable pure ASTs only (zero I/O, zero
   unbounded math such as `factorial(n)` during parse).
9. Binary framing **MUST** use `SequenceReader<byte>` + `BinaryPrimitives`,
   `checked` `long` math, and `0 <= bodyLength <= maxBodyLength`.
10. Decompression (`ZLibStream`, `DeflateStream`, `GZipStream`) **MUST** read in
    fixed chunks enforcing `checked(total + read) <= maxOutputBytes`.
11. Untrusted `FlatBuffers` payloads **MUST** pass `Verifier.VerifyBuffer` and
    include a multi-element union-vector regression test.
12. `ANTLR4` grammars **SHOULD** run two-stage `SLL` (`BailErrorStrategy`) ->
    `LL` fallback with stripped console listeners and bounded error collectors.
13. Template engines on user-authored templates **MUST** disable arbitrary
    reflection, restrict file-system loaders, cap iterations/output, and isolate
    environments.
14. Parsers **MUST** avoid `null!`/`default!`/`!.` and unexpected `return null;`;
    return `Try*(out var result)`, `Result<T, E>`, `Option<T>`, or `string.Empty`.
15. AST nodes and token records **MUST** be immutable (`sealed record`,
    `readonly record struct`, `ImmutableArray<T>`).
16. Decoders **MUST** slice `ReadOnlySpan<T>` / `ReadOnlySequence<byte>` /
    `SequenceReader<byte>` instead of calling `.ToArray()` or `.Substring()`.
17. Internal parser helpers and grammars **MUST** default to `internal sealed`
    / `internal static` (reserve `public` for exported API surfaces).

## 2. Positive Replacement Table

| Preferred Idiom | Deprecated / Risky Form |
| --- | --- |
| `[GeneratedRegex(..., NonBacktracking)]` | Unbounded backtracking `new Regex(...)` |
| `Parlot 2.0` `[GenerateParser]` / Pratt | `Parlot 1.x` / `Expression.Compile` / `IntCalc` |
| `Pidgin` / `Superpower` left-factored | Nested `Try(a).Or(Try(b))` inside `Many` |
| `maxDepth` + `EnsureSufficientExecutionStack` | Unbounded recursion (`StackOverflowException`) |
| `SequenceReader<byte>` + `checked` `long` math | Unchecked `headerSize + bodyLength` |
| Chunked `ZLibStream` loop with byte cap | `DeflateStream.CopyTo(MemoryStream)` |
| `FlatBuffers` `Verifier` + union regression test | Direct `GetRootAs*(new ByteBuffer(untrusted))` |
| C# list patterns / `BoundedObjectCursor<T>` | Unbounded `IronMeta` `memo_table` |
| `Fluid` / `DotLiquid` `Drop` + `NullFileProvider` | Razor compilation or raw `WriteSafeString` |

## 3. Pass 2 Read-Only Verification Checklist

- [ ] Target TFM <= `.NET 10`; EOL upstream TFMs flagged explicitly.
- [ ] Pre-parse byte/char/token/line/template caps enforced on all entry points.
- [ ] Zero `Expression.Compile`, `CopyTo(MemoryStream)`, or `MaxBufferedCharacters = int.MaxValue`.
- [ ] Zero unchecked binary length arithmetic or missing `0 <= len <= max`.
- [ ] Zero `null!`/`default!`/`!.` suppressions in parser or AST files.
- [ ] Redacted error messages at trust boundaries (no raw input or path leaks).
- [ ] Fuzz/property tests (`SharpFuzz` / `FsCheck`) and minimized crash corpus committed.
