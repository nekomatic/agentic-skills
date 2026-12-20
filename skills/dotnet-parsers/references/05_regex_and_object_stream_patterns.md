# 05 - `[GeneratedRegex]` `NonBacktracking` & Object-Stream Patterns

Not every parsing task needs a full combinator library or grammar generator.
`.NET 8-10` ships zero-dependency, Native AOT-safe primitives for linear-time
flat matching and bounded structural matching over token/AST arrays.

## 1. `[GeneratedRegex]` with `RegexOptions.NonBacktracking`

`RegexOptions.NonBacktracking` compiles regexes into a linear-time NFA/DFA
engine with **guaranteed `O(n)` worst-case runtime**, permanently eliminating
catastrophic backtracking (ReDoS).

```csharp
using System.Text.RegularExpressions;

internal static partial class HeaderLinePatterns
{
    [GeneratedRegex(
        @"^(?<key>[a-zA-Z0-9\-]{1,64})\s*:\s*(?<val>[^\r\n]{0,256})$",
        RegexOptions.NonBacktracking | RegexOptions.CultureInvariant)]
    private static partial Regex HeaderRegex();

    public static bool TryParse(string line, out string key, out string value)
    {
        key = string.Empty;
        value = string.Empty;
        if (line.Length > 330)
            return false;

        var match = HeaderRegex().Match(line);
        if (!match.Success)
            return false;

        key = match.Groups["key"].Value;
        value = match.Groups["val"].Value;
        return true;
    }
}
```

- Always pair `RegexOptions.NonBacktracking` with `RegexOptions.CultureInvariant`
  and an explicit input length cap.
- Use `Regex.EnumerateMatches(ReadOnlySpan<char>)` when you only need slice
  indices and want zero `Match` object allocations.
- `NonBacktracking` intentionally rejects backreferences and lookarounds. If you
  need balanced nested delimiters, switch to `Parlot 2.0`, `Superpower`, or a
  bounded stack scanner -- **never** fall back to unbounded backtracking regex.

## 2. C# 11-14 List & Property Patterns on Bounded Spans

Once input is tokenized into a small bounded span, C# list patterns express
structural rules concisely with zero reflection and zero heap allocations:

```csharp
internal readonly record struct CmdTok(string Kind, string Text);

internal static class CommandPatternMatcher
{
    public static bool TryMatch(
        ReadOnlySpan<CmdTok> tokens,
        out string verb,
        out string target,
        out int flagCount)
    {
        verb = string.Empty;
        target = string.Empty;
        flagCount = 0;

        if (tokens is [{ Kind: "VERB", Text: var v }, { Kind: "IDENT", Text: var t }, .. var rest]
            && rest.Length <= 8)
        {
            verb = v;
            target = t;
            flagCount = rest.Length;
            return true;
        }

        return false;
    }
}
```

## 3. Bounded Generic Object-Stream Cursor

When matching typed events, tokens, or IR nodes (without taking an EOL
`IronMeta` dependency), guard every cursor step with an explicit `maxSteps`
budget:

```csharp
using System.Diagnostics.CodeAnalysis;

internal sealed class BoundedObjectCursor<T>(IReadOnlyList<T> items, int maxSteps = 50_000)
{
    private int _index;
    private int _steps;

    public bool AtEnd => _index >= items.Count;
    public int Position => _index;

    public bool TryTake(Func<T, bool> predicate, [MaybeNullWhen(false)] out T matched)
    {
        if (++_steps > maxSteps)
            throw new InvalidDataException($"Object cursor exceeded {maxSteps} steps.");

        if (_index < items.Count && predicate(items[_index]))
        {
            matched = items[_index++];
            return true;
        }

        matched = default;
        return false;
    }

    public void Rewind(int position)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(position);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(position, items.Count);
        _index = position;
    }
}
```

## 4. Multi-Pass Compiler / Transpiler Pipeline

For any non-trivial DSL or query language, structure processing as strict
isolated stages:

```text
Raw Input -> [Bounds Check] -> Lex/Parse -> Immutable AST/IR -> Validate (depth/types/budget) -> Evaluate / Emit
```

Never couple evaluation, I/O, or code emission into lexer/parser callbacks.
