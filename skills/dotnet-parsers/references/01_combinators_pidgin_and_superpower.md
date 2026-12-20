# 01 - Pidgin Combinators & Superpower Two-Stage Parsers

Use **Pidgin** for concise functional combinators over `char`, `byte`, or typed
token streams, and **Superpower** when two-stage lexing plus best-in-class
human-readable syntax diagnostics matter more than peak throughput.

## Contents

- [1. Pidgin: `Rec`, `ParseState` & `Try` Hygiene](#1-pidgin-rec-parsestate--try-hygiene)
- [2. Pidgin: `ExpressionParser.Build` Precedence](#2-pidgin-expressionparserbuild-precedence)
- [3. Pidgin: Abstract `TToken` Streams](#3-pidgin-abstract-ttoken-streams)
- [4. Superpower: `TokenizerBuilder` & `TokenListParser`](#4-superpower-tokenizerbuilder--tokenlistparser)
- [5. Safety & Anti-Pattern Notes](#5-safety--anti-pattern-notes)

## 1. Pidgin: `Rec`, `ParseState` & `Try` Hygiene

- **Upstream TFM note**: Pidgin historically targets `net7.0` (an EOL TFM). Verify
  compatibility, trimming behavior, and maintenance cadence in your `.NET 8-10`
  host before taking it on a critical path.
- **No built-in recursion limit**: Pidgin uses recursive calls and `ParseState`
  rewind frames. Pre-scan input length and delimiter nesting depth (`(`, `[`,
  `{`) **before** calling `Parse(...)`.
- **`OneOf` + `Try` rule**: Pidgin only backtracks to the next `OneOf` branch if
  the failing branch consumed **zero** input. Wrap only minimal fixed-length
  discriminating prefixes with `Try(...)` -- never wrap entire nested subtrees.
- **Forward references**: Use `Rec(() => ...)` for mutually recursive rules.

```csharp
using System.Collections.Immutable;
using Pidgin;
using static Pidgin.Parser;
using static Pidgin.Parser<char>;

public abstract record ListVal;
public sealed record WordVal(string Text) : ListVal;
public sealed record GroupVal(ImmutableArray<ListVal> Items) : ListVal;

internal static class BoundedListGrammar
{
    private static readonly Parser<char, string> Word =
        LetterOrDigit.AtLeastOnceString();

    public static readonly Parser<char, ListVal> Root = Rec(() =>
        OneOf<char, ListVal>(
            Word.Select<ListVal>(static w => new WordVal(w)),
            Char('[').Then(SkipWhitespaces)
                .Then(Root.Before(SkipWhitespaces)
                    .Separated(Char(',').Then(SkipWhitespaces)))
                .Before(Char(']'))
                .Select<ListVal>(static items => new GroupVal([.. items])))).Before(End);
}
```

> Use `System.Text.Json` or `XmlReader` (`DtdProcessing.Prohibit`) for real JSON
> or XML payloads; reserve combinators for custom DSLs and query languages.

## 2. Pidgin: `ExpressionParser.Build` Precedence

`ExpressionParser.Build` stacks operator tiers from highest precedence (index 0)
to lowest precedence without manual left-recursion elimination:

```csharp
using Pidgin;
using Pidgin.Expression;
using static Pidgin.Parser;
using static Pidgin.Parser<char>;

public abstract record MathAst;
public sealed record NumAst(long Value) : MathAst;
public sealed record NegAst(MathAst Inner) : MathAst;
public sealed record BinAst(char Op, MathAst Left, MathAst Right) : MathAst;

internal static class MathExprGrammar
{
    private static Parser<char, T> Tok<T>(Parser<char, T> p) => p.Before(SkipWhitespaces);

    private static Parser<char, Func<MathAst, MathAst, MathAst>> BinOp(char c) =>
        Tok(Char(c)).ThenReturn<Func<MathAst, MathAst, MathAst>>((l, r) => new BinAst(c, l, r));

    private static readonly Parser<char, Func<MathAst, MathAst>> Neg =
        Tok(Char('-')).ThenReturn<Func<MathAst, MathAst>>(static e => new NegAst(e));

    public static readonly Parser<char, MathAst> Expr = ExpressionParser.Build<char, MathAst>(
        term => OneOf(
            Tok(LongNum).Select<MathAst>(static n => new NumAst(n)),
            Tok(Char('(')).Then(term).Before(Tok(Char(')')))),
        [
            [Operator.Prefix(Neg)],
            [Operator.InfixL(BinOp('*')), Operator.InfixL(BinOp('/'))],
            [Operator.InfixL(BinOp('+')), Operator.InfixL(BinOp('-'))]
        ]).Before(End);
}
```

## 3. Pidgin: Abstract `TToken` Streams

`Parser<TToken, T>` operates over any token struct (not just `char`), removing
whitespace noise from grammar rules and enabling binary/event sequence parsing:

```csharp
using Pidgin;
using static Pidgin.Parser;

public enum TokKind { Ident, Colon, Value, Eof }
internal readonly record struct Tok(TokKind Kind, string Text);

internal static class HeaderTokenGrammar
{
    private static Parser<Tok, Tok> Expect(TokKind kind) =>
        Token<Tok>(t => t.Kind == kind);

    public static readonly Parser<Tok, (string Key, string Value)> Line =
        Map(static (k, _, v) => (k.Text, v.Text),
            Expect(TokKind.Ident),
            Expect(TokKind.Colon),
            Expect(TokKind.Value))
        .Before(Expect(TokKind.Eof));
}
```

## 4. Superpower: `TokenizerBuilder` & `TokenListParser`

Superpower (`netstandard2.0;net8.0;net10.0`, Apache-2.0) separates scanning from
parsing and tracks exact source line/column spans on every token for pinpoint
user-facing messages (e.g., `unexpected '}', expected identifier`).

- Always pass `requireDelimiters: true` on keyword matches (`"and"`, `"or"`) so
  identifiers like `"android"` do not split incorrectly.
- Use `.TryTokenize` + `.TryParse` (returning `Result<T>`) instead of throwing
  `ParseException` for expected user syntax mistakes.
- Bound **both** character length (pre-tokenize) and token count (post-tokenize)
  before invoking `TokenListParser`.
- Anchor root rules with `.AtEnd()` so trailing tokens are rejected.
- Redact raw user snippets when forwarding `FormatErrorMessageFragment` across
  untrusted API boundaries.

See `examples/superpower_two_stage/` for a complete two-stage skeleton with
tokenizer enum, LINQ token parser, bounds checks, and span diagnostics.

## 5. Safety & Anti-Pattern Notes

- **Never copy `Superpower` `sample/IntCalc`'s `expr.Compile()`**: runtime
  `Expression.Compile()` breaks Native AOT and incurs dynamic-method churn. Emit
  an immutable AST and evaluate with `checked` math and a depth counter.
- **Left-factor shared prefixes**: Replace `OneOf(Try(A.Then(X)), Try(A.Then(Y)))`
  with `A.Then(OneOf(X, Y))` to avoid `O(2^n)` backtracking.
- **Bound `Separated`/`Many` counts**: Reject oversized collections inside AST
  validation or a bounded accumulator.
