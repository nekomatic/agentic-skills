# Parser Security & Bounds Static Gate Rules (<= .NET 10)

Distilled from cross-source engineering best practices and official documentation.

| Rule ID | Severity | Category | Condition Detected | Remediation |
| --- | --- | --- | --- | --- |
| `PRS001` | `ERROR` | ReDoS | `new Regex(...)` without `NonBacktracking` or `TimeSpan` timeout | Use `[GeneratedRegex]` + `RegexOptions.NonBacktracking` or explicit `matchTimeout` |
| `PRS002` | `ERROR` | Memory Bound | `MaxBufferedCharacters = int.MaxValue` | Configure finite streaming buffer cap |
| `PRS003` | `ERROR` | Zip Bomb | Decompression stream `.CopyTo(...)` without cap | Read in a fixed buffer loop aborting past `maxOutputBytes` |
| `PRS004` | `WARN` | Integer Overflow | Unchecked `headerSize + bodyLength` | Use `checked(...)` math + `0 <= bodyLength <= maxFrameBytes` |
| `PRS005` | `WARN` | Bounds Check | `BYTEBUFFER_NO_BOUNDS_CHECK` symbol | Remove on untrusted buffers and call `Verifier.VerifyBuffer(...)` |
| `PRS006` | `WARN` | AOT / OOM | `Expression.Compile` or unbounded `memo_table` | Use Roslyn `[GenerateParser]` / cap packrat memoization |
| `PRS007` | `WARN` | Allocation | `.Substring(` string copy in parser code | Use `ReadOnlySpan<char>.Slice(...)` / `.AsSpan` for zero-copy parsing |

## Additional Hardening

- Pair static checks with `SharpFuzz` / `CsCheck` property tests for truncated, huge-length, and deeply nested inputs.
- Enforce `MaxRecursionDepth` / `RuntimeHelpers.EnsureSufficientExecutionStack` on recursive-descent parsers.
