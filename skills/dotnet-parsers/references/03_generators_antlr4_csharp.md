# 03 - ANTLR4 C# Runtime, Two-Stage SLL->LL & Visitors

`ANTLR4` (`Antlr4.Runtime.Standard`, **BSD-3-Clause**) implements adaptive
`ALL(*)` parsing with direct left-recursion support and multi-language `.g4`
targets (C#, Java, TypeScript, Python, Go). **Upstream TFM note**: the runtime
project targets `net5.0`; validate compatibility and trimming in your exact
`.NET 8/9/10` host.

## Contents

- [1. Two-Stage `PredictionMode.SLL` -> `LL` Parsing](#1-two-stage-predictionmodesll---ll-parsing)
- [2. Bounded `IAntlrErrorListener` (No Console Noise)](#2-bounded-iantlrerrorlistener-no-console-noise)
- [3. Pure Visitor vs Listener vs Embedded Actions](#3-pure-visitor-vs-listener-vs-embedded-actions)
- [4. Semantic Predicates & DFA Cache Hygiene](#4-semantic-predicates--dfa-cache-hygiene)
- [5. Attribution & Licensing Notice](#5-attribution--licensing-notice)

## 1. Two-Stage `PredictionMode.SLL` -> `LL` Parsing

`SLL` skips expensive full-context ATN simulation on the common unambiguous
path. Configure `BailErrorStrategy` on `SLL` so the first mismatch or ambiguity
throws `ParseCancellationException` immediately, then reset and fall back to
`LL` with `DefaultErrorStrategy`.

```csharp
using Antlr4.Runtime;
using Antlr4.Runtime.Atn;
using Antlr4.Runtime.Misc;

internal static class TwoStageAntlrRunner
{
    public static TTree Parse<TLexer, TParser, TTree>(
        string input,
        int maxChars,
        int maxErrors,
        Func<ICharStream, TLexer> makeLexer,
        Func<ITokenStream, TParser> makeParser,
        Func<TParser, TTree> root)
        where TLexer : Lexer
        where TParser : Parser
        where TTree : IParseTree
    {
        ArgumentNullException.ThrowIfNull(input);
        if (input.Length > maxChars)
            throw new InvalidDataException($"Input exceeds {maxChars} characters.");

        var chars = CharStreams.fromString(input);
        var lexer = makeLexer(chars);
        lexer.RemoveErrorListeners();
        var listener = new BoundedErrorCollector(maxErrors);
        lexer.AddErrorListener(listener);

        var tokens = new CommonTokenStream(lexer);
        var parser = makeParser(tokens);
        parser.RemoveErrorListeners();
        parser.Interpreter.PredictionMode = PredictionMode.SLL;
        parser.ErrorHandler = new BailErrorStrategy();

        try
        {
            return root(parser);
        }
        catch (ParseCancellationException)
        {
            tokens.Reset();
            parser.Reset();
            parser.AddErrorListener(listener);
            parser.ErrorHandler = new DefaultErrorStrategy();
            parser.Interpreter.PredictionMode = PredictionMode.LL;
            return root(parser);
        }
    }
}
```

## 2. Bounded `IAntlrErrorListener` (No Console Noise)

Default `ConsoleErrorListener<T>` writes raw lines to `stderr`, leaks rule
names, and has no error cap. Replace **both** lexer and parser listeners:

```csharp
using Antlr4.Runtime;

internal sealed record ParserDiagnostic(int Line, int Column, string Code);

internal sealed class BoundedErrorCollector(int maxErrors)
    : IAntlrErrorListener<int>, IAntlrErrorListener<IToken>
{
    private readonly int _cap = Math.Max(1, maxErrors);
    private readonly List<ParserDiagnostic> _items = [];

    public IReadOnlyList<ParserDiagnostic> Diagnostics => _items;

    public void SyntaxError(
        TextWriter output, IRecognizer recognizer, int offendingSymbol,
        int line, int charPositionInLine, string msg, RecognitionException e)
        => Add(line, charPositionInLine, "LEX_ERROR");

    public void SyntaxError(
        TextWriter output, IRecognizer recognizer, IToken offendingSymbol,
        int line, int charPositionInLine, string msg, RecognitionException e)
        => Add(line, charPositionInLine, "PARSE_ERROR");

    private void Add(int line, int col, string code)
    {
        if (_items.Count >= _cap)
            throw new OperationCanceledException("Syntax error limit exceeded.");
        _items.Add(new ParserDiagnostic(line, col, code));
    }
}
```

## 3. Pure Visitor vs Listener vs Embedded Actions

- **Pure Visitor (`-visitor`)**: Recommended for transforming parse trees into
  immutable AST records (`sealed record`). Enforce `maxDepth` plus
  `RuntimeHelpers.EnsureSufficientExecutionStack()` in recursive visit methods.
- **Listener (`ParseTreeWalker.Default.Walk`)**: Ideal for validation, metrics,
  and node-budget counting passes that do not return typed values per node.
- **Embedded `.g4` Actions (`{ ... }`)**: Avoid! They tie the grammar to C#,
  execute on speculative paths, and mix I/O or unbounded computation into
  parsing. Use labeled grammar alternatives (`# AddExpr`, `# NumberExpr`) and
  emit a pure AST instead.

## 4. Semantic Predicates & DFA Cache Hygiene

- Semantic predicates (`{ ... }?`) run during `SLL`/`LL` prediction, potentially
  multiple times and out of source order. Keep them pure, `O(1)`, and
  allocation-free.
- `ParserATNSimulator` caches DFA states statically per grammar class. Under
  high adversarial input variety, monitor heap growth and invoke
  `parser.Interpreter.ClearDFA()` only during controlled maintenance windows
  (calling it per request destroys throughput).
- Remember that C# target code differs from Java (`_input.LA(1)` vs
  `this._input.LA(1)`); isolate target helpers behind a `partial class` base or
  `superClass` option.
- Cap `CommonTokenStream` materialization via `maxChars` or a bounded
  `ITokenSource` wrapper to reject token bombs.

## 5. Attribution & Licensing Notice

`ANTLR4` and its C# runtime are distributed under the **BSD-3-Clause License**.
Preserve the upstream copyright notice and disclaimer when shipping generated
parser sources or the runtime package.
