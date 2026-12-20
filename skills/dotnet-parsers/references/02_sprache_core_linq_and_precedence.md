# 02 - Sprache Core: LINQ Combinators, `Parse.Ref` & Precedence

`Sprache` is a classic lightweight C# monadic parser combinator library
(`delegate IResult<T> Parser<out T>(IInput input)`). While greenfield
high-throughput Native AOT paths should prefer `Parlot 2.0` or `Superpower`,
Sprache remains widely used in existing `.NET` DSLs and template parsers.

## 1. LINQ Query Syntax (`SelectMany`, `Where`, `Return`)

C# LINQ comprehension syntax maps directly onto Sprache's monadic combinators:

- `from x in p1 from y in p2 select f(x, y)` lowers to `SelectMany`, threading
  the `IInput` remainder automatically without manual cursor plumbing.
- `where predicate(x)` lowers to `Where`, failing the current branch cleanly
  when a semantic check returns `false`.
- `Parse.Return(value)` injects a constant value without consuming input (useful
  for epsilon / default branches).

```csharp
using Sprache;

internal sealed record VersionTag(int Major, int Minor);

internal static class VersionGrammar
{
    private static readonly Parser<int> Number =
        Parse.Digit.AtLeastOnce().Text().Select(int.Parse);

    public static readonly Parser<VersionTag> Tag =
        from v in Parse.Char('v')
        from major in Number
        from dot in Parse.Char('.')
        from minor in Number
        where major >= 0 && minor >= 0
        select new VersionTag(major, minor);
}
```

## 2. Cyclic & Forward Rules with `Parse.Ref`

Because C# initializes `static readonly` fields strictly in declaration order,
referencing a parser field declared lower in the class captures `null` and
throws `NullReferenceException` at runtime. Wrap every cyclic or forward
reference in `Parse.Ref(() => Target)`:

```csharp
using Sprache;

internal abstract record MiniExpr;
internal sealed record AtomExpr(string Text) : MiniExpr;
internal sealed record GroupExpr(IReadOnlyList<MiniExpr> Items) : MiniExpr;

internal static class MiniGroupGrammar
{
    private static readonly Parser<MiniExpr> Item =
        Parse.Ref(() => GroupParser)
            .Or(Parse.LetterOrDigit.AtLeastOnce().Text().Select(static t => (MiniExpr)new AtomExpr(t)));

    private static readonly Parser<MiniExpr> GroupParser =
        from open in Parse.Char('[').Token()
        from items in Item.DelimitedBy(Parse.Char(',').Token()).Optional()
        from close in Parse.Char(']').Token()
        select (MiniExpr)new GroupExpr(items.GetOrElse([]).ToArray());
}
```

> Sprache has **no built-in `MaxRecursionDepth` guard**. Always cap input length
> and pre-scan nesting depth (e.g., `[` count) before invoking recursive rules
> on untrusted input to prevent uncatchable `StackOverflowException`.

## 3. Left-Recursion Elimination

Because Sprache is top-down recursive descent, left-recursive rules such as
`Expr -> Expr '|' Filter` recurse infinitely and crash the process. Rewrite
left recursion into `Head` followed by repeated `(Separator, Right)` folded
left-to-right with `Aggregate`:

```csharp
using Sprache;

internal static class PipeGrammar
{
    private static readonly Parser<string> Ident =
        Parse.Letter.AtLeastOnce().Text().Token();

    public static readonly Parser<string> Pipeline =
        from head in Ident
        from filters in Parse.Char('|').Token()
            .Then(_ => Ident)
            .Many()
        select filters.Aggregate(head, static (acc, fn) => $"{fn}({acc})");
}
```

## 4. Operator Precedence with `ChainOperator`

Stratify precedence from tightest to loosest using:
- `Parse.ChainRightOperator(op, operand, apply)` for right-associative ops
  (e.g., exponentiation `^`).
- `Parse.ChainOperator(op, operand, apply)` for left-associative ops
  (e.g., `* / %`, then `+ -`).
- `Parse.XChainOperator` / `Parse.XChainRightOperator` when the operator token
  uniquely commits the branch (cut semantics -- better error reporting and less
  backtracking).

```csharp
using Sprache;

internal abstract record CalcAst;
internal sealed record LitAst(long Value) : CalcAst;
internal sealed record BinAst(char Op, CalcAst Left, CalcAst Right) : CalcAst;

internal static class CalcGrammar
{
    private static readonly Parser<char> MulOp =
        Parse.Char('*').Or(Parse.Char('/')).Token();

    private static readonly Parser<char> AddOp =
        Parse.Char('+').Or(Parse.Char('-')).Token();

    private static readonly Parser<CalcAst> Number =
        Parse.Digit.AtLeastOnce().Text().Token()
            .Select(static s => (CalcAst)new LitAst(long.Parse(s, System.Globalization.CultureInfo.InvariantCulture)));

    private static readonly Parser<CalcAst> Factor =
        Parse.Ref(() => Expr)
            .Contained(Parse.Char('(').Token(), Parse.Char(')').Token())
            .XOr(Number);

    private static readonly Parser<CalcAst> Term =
        Parse.XChainOperator(MulOp, Factor, static (op, l, r) => new BinAst(op, l, r));

    public static readonly Parser<CalcAst> Expr =
        Parse.XChainOperator(AddOp, Term, static (op, l, r) => new BinAst(op, l, r));
}
```

## Operational Notes

- Notice `long.TryParse` should replace `long.Parse` on untrusted input to avoid
  `OverflowException` on huge digit runs (use `.Where(...)` or checked custom
  parsers returning a clean syntax error).
- Read [02_sprache_whitespace_context_and_targets.md](02_sprache_whitespace_context_and_targets.md)
  for `.Token()` boundaries, `Commented`, `XOr` vs `Or`, `.End()`, and target
  selection (`AST` vs `Expression`).
