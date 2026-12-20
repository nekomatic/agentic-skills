# 03 - CSLY, Pegasus, Irony & IronMeta Migration

This reference covers C#-embedded `LL(1)`/Pratt parsing with **CSLY** and
maintenance/migration guidance for legacy **Pegasus**, **Irony**, and
**IronMeta** grammars.

## Contents

- [1. CSLY: `[Lexeme]`, `[Operation]` Pratt & Pure ASTs](#1-csly-lexeme-operation-pratt--pure-asts)
- [2. CSLY: `IndentationAWare` & `[TokenCallback]`](#2-csly-indentationaware--tokencallback)
- [3. Pegasus Packrat GC & `CacheKey` Caveats](#3-pegasus-packrat-gc--cachekey-caveats)
- [4. Irony `LALR(1)` Conflict Gate](#4-irony-lalr1-conflict-gate)
- [5. IronMeta (`net5.0`) Offline Boundary](#5-ironmeta-net50-offline-boundary)
- [6. Legacy Migration Playbook](#6-legacy-migration-playbook)

## 1. CSLY: `[Lexeme]`, `[Operation]` Pratt & Pure ASTs

`CSLY` (`netstandard2.0;net8.0`, MIT) builds `LL(1)` EBNF + Pratt operator
parsers from C# attributes without an external `.g4` compiler step.

- Define tokens on an `enum` with `[Lexeme(GenericToken.*)]` (rule order
  matters for overlapping tokens).
- Use `[Operation((int)Tok.Op, Affix.InFix, Associativity.Left, prec)]`,
  `[Prefix]`, `[Postfix]`, and `[Operand]` for precedence climbing.
- Use `[d]` (discard) on punctuation (`LPAREN [d]`) to keep action signatures
  clean.
- **Always emit immutable AST records** from `[Production]`/`[Operation]`
  methods; never run unbounded loops (such as `factorial(n)`) inside grammar
  actions.
- Build `Parser<TToken, TAst>` **once** at startup via
  `ParserBuilder<TToken, TAst>.BuildParser(...)` and assert `!result.IsError`.
  Because `ParserBuilder` uses reflection, verify trimming/Native AOT support
  before selecting CSLY for AOT services.

```csharp
using sly.lexer;
using sly.parser.generator;

public enum OpTok
{
    [Lexeme(GenericToken.Double)] Num = 1,
    [Lexeme(GenericToken.SugarToken, "+")] Plus = 2,
    [Lexeme(GenericToken.SugarToken, "*")] Mul = 3,
    [Lexeme(GenericToken.SugarToken, "(")] LParen = 4,
    [Lexeme(GenericToken.SugarToken, ")")] RParen = 5
}

public abstract record OpAst;
public sealed record NumAst(double Value) : OpAst;
public sealed record BinAst(OpTok Op, OpAst Left, OpAst Right) : OpAst;

[ParserRoot("expr")]
internal sealed class SafeCslyParser
{
    [Production("expr : SafeCslyParser_expressions")]
    public OpAst Root(OpAst node) => node;

    [Operation((int)OpTok.Plus, Affix.InFix, Associativity.Left, 10)]
    public OpAst Add(OpAst l, Token<OpTok> op, OpAst r) => new BinAst(op.TokenID, l, r);

    [Operation((int)OpTok.Mul, Affix.InFix, Associativity.Left, 20)]
    public OpAst Mul(OpAst l, Token<OpTok> op, OpAst r) => new BinAst(op.TokenID, l, r);

    [Operand]
    [Production("operand : Num")]
    public OpAst Number(Token<OpTok> tok) => new NumAst(tok.DoubleValue);

    [Production("operand : LParen [d] SafeCslyParser_expressions RParen [d]")]
    public OpAst Group(OpAst inner) => inner;
}
```

## 2. CSLY: `IndentationAWare` & `[TokenCallback]`

- Enable Python/YAML-style blocks via `[Lexer(IndentationAWare = true)]` (note
  the exact upstream casing with capital `W`). Reject or normalize mixed tabs
  and pre-scan max line count and leading whitespace columns before parsing so
  deep indentation cannot trigger `StackOverflowException`.
- Keep `[TokenCallback]` handlers pure, culture-invariant (`ToUpperInvariant`,
  `StringComparison.Ordinal`), and free of `ToCharArray()` heap churn (slice
  `string.AsMemory()` directly).
- Treat CSLY's experimental source-generator extensions as prototypes rather
  than full replacements for `Parlot 2.0` `[GenerateParser]`.

## 3. Pegasus Packrat GC & `CacheKey` Caveats

- **Status**: Low maintenance (`netstandard2.0;netcoreapp2.0`, MIT). Not a
  greenfield `.NET 8-10` default.
- **Risk**: `Pegasus.Common.CacheKey` allocates a heap object per
  `(ruleName, stateKey, location)` entry for memoized rules (`-memoize`),
  growing as `O(rules * positions)` RAM with zero global eviction cap.
- **Mitigations**: Enforce strict `maxInputChars` and timeouts before calling
  legacy `.peg` parsers. Never enable `PerformanceTracer` in steady-state
  production; wrap it with an event cap for offline diagnostics only.

## 4. Irony `LALR(1)` Conflict Gate

- **Status**: Low maintenance (`netstandard2.0;net8.0`, MIT), reflection-heavy
  table construction (incompatible with strict Native AOT).
- **Risk**: Silent shift-reduce (SR) and reduce-reduce (RR) conflicts can alter
  language semantics unexpectedly.
- **CI Gate**: Build `LanguageData(grammar)` once and fail startup/CI if any
  `language.Errors` entry has `Level >= ErrorLevel.Warning`.

```csharp
using Irony.Parsing;

internal static class IronyConflictGate
{
    public static Parser BuildOrThrow(Grammar grammar)
    {
        var data = new LanguageData(grammar);
        var issues = data.Errors
            .Where(static m => m.Level >= ErrorLevel.Warning)
            .Select(static m => $"{m.Level}: {m.Message}")
            .ToArray();
        if (issues.Length > 0)
            throw new InvalidOperationException($"LALR(1) conflicts: {string.Join("; ", issues)}");
        return new Parser(data);
    }
}
```

## 5. IronMeta (`net5.0`) Offline Boundary

- **Status**: Inactive, targets **EOL `net48;netcoreapp3.1;net5.0`** (BSD-3).
- **Risk**: Unbounded 3-level `memo_table` in `Memoizer` grows `O(R * N)` on
  adversarial inputs.
- **Policy**: **Do NOT ship IronMeta in production `.NET 8-10` services.** Use
  it strictly for offline study of OMeta generic `TInput` rewriting; replace
  production object-stream matching with C# list patterns or `Superpower` /
  `Parlot 2.0`.

## 6. Legacy Migration Playbook

1. Freeze legacy behavior with a golden corpus (valid, invalid, and fuzz cases).
2. Cap input size and nesting depth around the legacy parser during migration.
3. Replace `Pegasus` highlighting/rules with `Superpower` or `Parlot 2.0`.
4. Replace `Irony` dynamic `ParseTreeNode` walking with typed immutable ASTs
   (`ANTLR4` visitor for complex multi-lang grammars, `CSLY`/`Parlot 2.0` for
   C#-only DSLs).
