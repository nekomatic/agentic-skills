# 01 - Parlot Streaming (`TextReader`) & Grammar Analysis

When parsing multi-megabyte logs, NDJSON feeds, or continuous text streams,
`Parlot` supports incremental `TextReader` parsing with compacting buffers,
early commit cuts, and offline static grammar analysis.

## Contents

- [1. Bounded Streaming with `ParseManyAsync`](#1-bounded-streaming-with-parsemanyasync)
- [2. Releasing Buffers Early with `.Commit()`](#2-releasing-buffers-early-with-commit)
- [3. Custom Streaming Parsers (`IsCompacting`)](#3-custom-streaming-parsers-iscompacting)
- [4. Offline Quality Gate with `GrammarAnalyzer`](#4-offline-quality-gate-with-grammaranalyzer)

## 1. Bounded Streaming with `ParseManyAsync`

Upstream `StreamParseOptions.MaxBufferedCharacters` defaults to **`int.MaxValue`**.
On untrusted streams, a single unterminated string or non-exclusive root choice
pins gigabytes in memory. **Always set `MaxBufferedCharacters` explicitly.**

```csharp
using System.Runtime.CompilerServices;
using Parlot;
using Parlot.Fluent;

internal static class StreamingLogReader
{
    public static async IAsyncEnumerable<T> ReadBoundedAsync<T>(
        Parser<T> recordParser,
        TextReader reader,
        int maxRecordChars,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recordParser);
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxRecordChars);

        var options = new StreamParseOptions
        {
            MaxBufferedCharacters = maxRecordChars
        };

        await foreach (var record in recordParser.ParseManyAsync(
            reader, options, cancellationToken: cancellationToken))
        {
            yield return record;
        }
    }
}
```

## 2. Releasing Buffers Early with `.Commit()`

A root `OneOf` without a lookup table pins the stream cursor until a branch
succeeds. Calling `.Commit()` after a discriminating keyword acts as a PEG cut,
allowing Parlot to discard consumed backtrack text immediately.

```csharp
using Parlot.Fluent;
using static Parlot.Fluent.Parsers;

internal static class LogLineGrammar
{
    public static Parser<string> Build()
    {
        var eventLine = Terms.Keyword("EVENT")
            .Commit() // Safe to release earlier buffer bytes after keyword match.
            .SkipAnd(Terms.Identifier())
            .Then(static id => $"EVT:{id}");

        var metricLine = Terms.Keyword("METRIC")
            .Commit()
            .SkipAnd(Terms.Identifier())
            .Then(static id => $"MET:{id}");

        return OneOf(eventLine, metricLine);
    }
}
```

> `ISeekable` jump tables and exclusive leading characters also avoid pinning
> during compacting `TextReader` reads. Note that `TextReader` source-generated
> choices keep first-character dispatch instead of packed prefix tables.

## 3. Custom Streaming Parsers (`IsCompacting`)

Custom `Parser<T>` subclasses touching `context.Scanner.Cursor` directly
(`Current`, `Span`, `Advance`, `Match`) must delegate via `context.ParseToken`
when `context.IsCompacting` is `true`, so refill boundaries remain transparent:

```csharp
using Parlot;
using Parlot.Fluent;

internal sealed class SafeTokenScanner : Parser<string>
{
    public override bool Parse(ParseContext context, ref ParseResult<string> result)
    {
        if (context.IsCompacting)
            return context.ParseToken(this, ref result);

        int start = context.Scanner.Cursor.Offset;
        if (!context.Scanner.ReadIdentifier(out var span))
            return false;

        result.Set(start, context.Scanner.Cursor.Offset, span.ToString());
        return true;
    }
}
```

## 4. Offline Quality Gate with `GrammarAnalyzer`

`Parlot.Analysis.GrammarAnalyzer.Analyze(parser)` inspects the parser graph via
reflection (`MaxFieldDepth = 4`) to flag common grammar defects (ambiguity,
unproductive patterns, slow choices). Run it in **JIT unit tests / CI**, never
per request and never in trimmed Native AOT startup paths.

```csharp
using Parlot.Analysis;
using Parlot.Fluent;

internal static class ParlotQualityGate
{
    public static void AssertNoFindings<T>(Parser<T> root)
    {
        var findings = GrammarAnalyzer.Analyze(root);
        if (findings.Count > 0)
        {
            var detail = string.Join(Environment.NewLine, findings.Select(static f => f.ToString()));
            throw new InvalidOperationException($"Grammar analysis findings:{Environment.NewLine}{detail}");
        }
    }
}
```

## Operational Notes

- Pair `StreamParseOptions.MaxBufferedCharacters` with a per-parse
  `CancellationToken` timeout and outer transport idle timeout.
- Repetition combinators stop automatically if a child succeeds without
  consuming input, preventing infinite empty-match loops.
- For zero-dependency Native AOT builds, prefer `Parlot.SourceGenerator`
  `TextReader` partial entry points (see `01_combinators_parlot_aot.md`).
