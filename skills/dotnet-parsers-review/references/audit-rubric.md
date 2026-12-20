# Parser DoS, Security & AOT Audit Rubric (`.NET 8--10`)

Distilled from cross-source engineering best practices and official documentation.

## Contents

- [1. Text Parsers, Generators & Combinators](#1-text-parsers-generators--combinators)
- [2. Binary, Zero-Copy & Abstract-Object Parsers](#2-binary-zero-copy--abstract-object-parsers)
- [3. Conditional Boundary Checks](#3-conditional-boundary-checks)
- [4. Pass 2 False-Positive Filter Checklist](#4-pass-2-false-positive-filter-checklist)

## 1. Text Parsers, Generators & Combinators

| Rule ID | Severity | Hazard Pattern | Pass 2 Verification | Recommended Replacement |
| --- | --- | --- | --- | --- |
| `PRS-REV-01` | `CONCERNS` | Calling `Expression.Lambda<Func<...>>(body).Compile` at runtime on parsed ASTs | Confirm whether service targets Native AOT or parses per-request user queries | Bounded AST interpreter or `Parlot 2.0` `[GenerateParser]` build-time codegen |
| `PRS-REV-02` | `BLOCK` | Leaving `Parlot` `StreamParseOptions.MaxBufferedCharacters = int.MaxValue` on untrusted streams, or unconditional `Pegasus` `CacheKey` packrat memoization | Inspect `StreamParseOptions` construction and grammar size | Set explicit `MaxBufferedCharacters` (e.g., `64 * 1024`) + input byte cap + avoid memo on LL(1)/Pratt |
| `PRS-REV-03` | `BLOCK` | Nested `Try(a).Or(Try(b))` inside `Many(...)` loops (exponential backtracking), or backtracking `Regex` without `matchTimeout` / `RegexOptions.NonBacktracking` | Check `Try(...)` nesting depth and regex options | Left-factor shared prefixes, use two-stage `Superpower`, or `[GeneratedRegex(..., RegexOptions.NonBacktracking)]` |
| `PRS-REV-04` | `BLOCK` | Evaluating expensive ops (`factorial(n)`, regex compile, I/O) directly inside grammar actions, or missing `MaxRecursionDepth` / `EnsureSufficientExecutionStack` | Trace semantic actions and recursive `Deferred`/`Rec` rules | Build pure AST first; enforce `MaxRecursionDepth` and execution budget in a separate pass |

## 2. Binary, Zero-Copy & Abstract-Object Parsers

| Rule ID | Severity | Hazard Pattern | Pass 2 Verification | Recommended Replacement |
| --- | --- | --- | --- | --- |
| `PRS-REV-05` | `BLOCK` | `DeflateStream.CopyTo(MemoryStream)` without max output byte cap (`ProcessZlib` bomb) | Confirm input is NOT strictly pre-verified trusted local asset | Chunked read loop checking `total += read; if (total > maxOutputBytes) throw` |
| `PRS-REV-06` | `BLOCK` | Computing frame sizes as `_headerSize + bodyLength` unchecked | Check arithmetic context (`checked` vs. unchecked) and `< 0` / `> max` checks | `checked` / `long` math rejecting `bodyLength` outside `[0, maxBody]` |
| `PRS-REV-07` | `BLOCK` | Calling `GetRootAs*(new ByteBuffer(untrustedBytes))` without `Verifier`, or relying unpatched on `VerifyVectorOfUnion` (uses stride 4 instead of 1) | Confirm trust boundary of incoming buffer and presence of union vectors | Always invoke `Verifier` on untrusted payloads and test/guard union-vector schemas |
| `PRS-REV-08` | `BLOCK` | Unbounded `IronMeta` `memo_table` / full `IEnumerable<T>` buffering into `List<T>` | Check whether tool runs only offline on small trusted inputs | Stream-length + memo-entry caps, or replace with `SequenceReader<byte>` / `Pidgin` |

### Minimal Bad -> Good Diff (Original `.NET 8--10` Bounded Zlib Decompression)

```diff
- using var zlib = new ZLibStream(input, CompressionMode.Decompress);
- using var ms = new MemoryStream();
- zlib.CopyTo(ms); // Zip-bomb OOM!
+ using var zlib = new ZLibStream(input, CompressionMode.Decompress);
+ var buf = ArrayPool<byte>.Shared.Rent(16 * 1024);
+ try
+ {
+     long total = 0; int read;
+     while ((read = await zlib.ReadAsync(buf.AsMemory(0, 16 * 1024), ct)) > 0)
+     {
+         total = checked(total + read);
+         if (total > maxOutputBytes) throw new InvalidDataException("Decompressed limit exceeded.");
+         output.Write(buf.AsSpan(0, read)); // IBufferWriter<byte> / bounded destination stream
+     }
+ }
+ finally { ArrayPool<byte>.Shared.Return(buf); }
```

## 3. Conditional Boundary Checks

- **`Parlot` `[GenerateParser]` / `[IncludeGenerators]`**: Flag `BLOCK` if untrusted third-party repos are built outside disposable isolated containers (build-time code execution).
- **`Kaitai Struct` / `IronMeta`**: Flag `CONCERNS` if used on live unseekable sockets or Native AOT production endpoints.
- **`BinarySerializer`**: Flag `CONCERNS` if targeting AOT without `BinarySerializer.SourceGeneration` or lacking `BoundedStream` / length-prefix caps.
- **`Handlebars` / `DotLiquid`**: Flag `CONCERNS` if rendering untrusted templates without render timeout, recursion cap, or strict member allowlist.

## 4. Pass 2 False-Positive Filter Checklist

- `[ ]` Confirm `RegexOptions.NonBacktracking` is NOT already set before filing.
- `[ ]` Confirm `Parlot` `[GenerateParser]` sets `MaxRecursionDepth` OR `ParseContext` enforces depth before filing.
- `[ ]` Confirm `FlatBuffers` input actually crosses a trust boundary before elevating missing `Verifier` to `BLOCK`.
- `[ ]` Recommend `SharpFuzz` / `FsCheck` only as `INFO` on high-risk public parsers.
