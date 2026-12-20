# Text Parsers: Generators, Combinators & Compiled C# Parsers

- **Domain**: `parsers-and-grammars`
- **Target Scope**: `.NET 8`, `.NET 9`, `.NET 10` (strictly `<= .NET 10`; older upstream TFMs noted honestly)
- **Side**: Server-Side & Client-Side C# Libraries / DSLs / Build-Time Codegen
- **Justification Rubric**: [5-Pillar Methodology](../../methodology.md)
- **Primary Evidence**: `INV-009/01`, `INV-009/02`, `INV-003/03`, `INV-038`

## 1. Context & When to Apply

Use this guide when selecting, implementing, or hardening text parsers in C#
(`.NET 8`--`.NET 10`) for DSLs, query/filter expressions, config formats, SQL
subsets, or multi-language grammars. Match the tool to grammar complexity,
Native AOT constraints, error-diagnostic quality, and untrusted-input DoS risk
rather than defaulting to fragile regexes or legacy dynamic IL emitters.

## 2. Decision & Justification Matrix ([+] vs. [ ] vs. [-])

| ID | Status | Practice / Pattern | Primary Pillars Driving Rating | Evidence |
| --- | --- | --- | --- | --- |
| `BP-01` | `[+]` | Use `Parlot 2.0` `[GenerateParser]` (`IIncrementalGenerator`) or hand-written RD/Pratt for AOT hot paths | Performance, AOT, Maintainability | `INV-009/02` P03, P10 (`sebastienros/parlot`) |
| `BP-02` | `[+]` | Use `Pidgin` (`ReadOnlySpan<char>`, `PooledList`) or `Superpower` (`Tokenizer` + `TokenListParser`) for pragmatic C# DSLs | Performance, Correctness, AOT | `INV-009/02` P06, P08, P09 |
| `BP-03` | `[+]` | Use `[GeneratedRegex]` with `RegexOptions.NonBacktracking` for flat lexical matching | Security, Performance, AOT | `INV-009/02` Matrix |
| `BP-04` | `[+]` | Enforce explicit `MaxRecursionDepth`, `MaxBufferedCharacters`, and `EnsureSufficientExecutionStack()` | Security, Correctness | `INV-009/02` P04, P05 (`Parlot` `ParseContext.cs`) |
| `BP-05` | `[+]` | Run `ANTLR4` two-stage `SLL` (`BailErrorStrategy`) -> `LL` fallback for complex multi-language grammars | Performance, Maintainability, Ops | `INV-009/01` P01--P04 (`antlr/antlr4`) |
| `BP-06` | `[+]` | Apply static left-recursion checking (`LeftRecursionChecker`) and Pratt precedence loops instead of left recursion | Correctness, Security | `INV-009/01` P08, P09 (`b3b00/csly`) |
| `BP-07` | `[+]` | Isolate `Token()` to outer boundaries, anchor root rules with `.End()`, use `XOr` cuts, and wrap cycles in `Parse.Ref` | Correctness, Maintainability | `INV-038/01`--`03` (`Octostache`, `Sprache`) |
| `CP-01` | `[ ]` | `CSLY` C#-attributed `LL(1)`/`EBNF` + `[Operation]` Pratt grammars | Maintainability, AOT | `INV-009/01` P07--P09 (`b3b00/csly`) |
| `CP-02` | `[ ]` | `Pegasus` (`.peg` -> C#) or `Irony` (C# `LALR(1)`) for legacy or existing grammars | Ops/Licensing, Maintainability, AOT | `INV-009/01` P05, P06, P10 |
| `CP-03` | `[ ]` | `Sprache` LINQ combinator DSLs (`SelectMany` context binding, `ChainOperator`, `Commented()`) | Maintainability, AOT, Security | `INV-038` (`Octostache`, `Sprache`) |
| `AP-01` | `[-]` | Runtime `Expression.Compile()` in AOT/untrusted parsers (`Parlot 1.x` legacy, `Superpower` `IntCalc` sample) | AOT, Security, Performance | `INV-009/02` P03, P10 (`IntCalc/Program.cs` L22) |
| `AP-02` | `[-]` | Leaving `Parlot` streaming `MaxBufferedCharacters = int.MaxValue` or unbounded `Pegasus` `CacheKey` packrat tables | Security, Memory/Performance | `INV-009/02` P04; `INV-009/01` P06 |
| `AP-03` | `[-]` | Nested `Try(...)` combinators causing exponential backtracking DoS | Security, Performance | `INV-009/02` P07, Checklist |
| `AP-04` | `[-]` | Unbounded arithmetic/quantifier evaluation inside grammar actions (`CSLY` factorial DoS) | Security, Correctness | `INV-009/01` (`SimpleExpressionParser.cs` L75-L76) |
| `AP-05` | `[-]` | Omitting `.End()` on root parsers, omitting `Parse.Ref` on cyclic static fields, or scaling pure `Or` combinators to full languages | Correctness, Maintainability | `INV-038/01` P01, `INV-038/03` P11, P15 |

## 3. Recommended Best Practices ([+]) & Conditional Patterns ([ ])

### `[+]` BP-01: Prefer `Parlot 2.0` `[GenerateParser]` or Hand-Written RD/Pratt for AOT Hot Paths
- **Why Best Practice**:
  - *Correctness/Concurrency*: Static emitted methods are pure, thread-safe, and free of hidden mutable state.
  - *Security*: Eliminates runtime dynamic IL generation and supports explicit recursion-depth limits at build time.
  - *Performance/Memory*: Inlined span/char scanning yields lowest allocations with zero delegate-dispatch overhead.
  - *Maintainability/AOT*: Compiles cleanly under `<PublishAot>true</PublishAot>` with zero runtime reflection; note `Parlot 2.0` (`main @ c2bfcd5`) intentionally replaced legacy `1.x` `Expression.Compile()` with Roslyn `IIncrementalGenerator`.
  - *Ops/Licensing/Cost*: BSD-3-Clause (`Parlot`); zero external Java/CLI toolchain required.
- **Why Not Alternatives**: Runtime `Expression.Compile()` (`Parlot 1.x`) incurs JIT latency and breaks Native AOT; heavyweight `ALL(*)` generators add unnecessary build tooling for small expression grammars.

```csharp
// Minimal original hand-written recursive-descent / Pratt sketch (AOT-safe, <= .NET 10)
public static bool TryParseInt(ReadOnlySpan<char> input, ref int pos, out int value)
{
    int start = pos;
    while (pos < input.Length && char.IsAsciiDigit(input[pos])) pos++;
    if (pos == start) { value = 0; return false; }
    return int.TryParse(input[start..pos], out value);
}
```

### `[+]` BP-02: Use `Pidgin` or `Superpower` for Ergonomic C# Combinator DSLs
- **Why Best Practice**:
  - *Correctness/Concurrency*: Immutable combinator graphs are safe to construct once (`static readonly`) and reuse across concurrent requests.
  - *Security*: Both libraries default to non-backtracking LL behavior; `Try(...)` / `.Try()` must be opted into explicitly.
  - *Performance/Memory*: `Pidgin` parses `ReadOnlySpan<char>` directly using `ArrayPool`-backed `PooledList` (`<IsAotCompatible>true</IsAotCompatible>`); `Superpower` separates lexing from parsing for clear positional diagnostics.
  - *Maintainability/AOT*: Pure C# composition with zero external grammar files or Java runtime.
  - *Ops/Licensing/Cost*: MIT (`Pidgin`, note EOL upstream `net7.0` TFM to monitor) and Apache-2.0 (`Superpower`, `net8.0`/`net10.0` tests).
- **Why Not Alternatives**: Hand-writing error-recovery diagnostics for user-facing query DSLs takes far longer than `Superpower`'s `[Token(Example = "...")]`; `ANTLR4` is overkill for 10-rule config parsers.

```csharp
using Superpower;
using Superpower.Model;
using Superpower.Parsers;
using Superpower.Tokenizers;

public enum FilterTok { [Token(Example = "field")] Ident, [Token(Example = "=")] Eq, Number }

public static class FilterGrammar
{
    public static readonly Tokenizer<FilterTok> Lexer = new TokenizerBuilder<FilterTok>()
        .Ignore(Span.WhiteSpace)
        .Match(Character.EqualTo('='), FilterTok.Eq)
        .Match(Numerics.Integer, FilterTok.Number)
        .Match(Identifier.CStyle, FilterTok.Ident)
        .Build();
}
```

### `[+]` BP-03: Use `[GeneratedRegex]` + `RegexOptions.NonBacktracking` for Flat Tokens
- **Why Best Practice**:
  - *Correctness/Concurrency*: Generates static compile-time state machines with explicit timeouts/bounds.
  - *Security*: `RegexOptions.NonBacktracking` guarantees **linear O(n) worst-case matching**, completely eliminating ReDoS.
  - *Performance/Memory*: Zero runtime regex compilation and zero-allocation `EnumerateMatches(ReadOnlySpan<char>)` on `.NET 8`--`.NET 10`.
  - *Maintainability/AOT*: Fully Native AOT-compatible; pairs cleanly with `MA0009` analyzer checks.
  - *Ops/Licensing/Cost*: Built into the `.NET` BCL (MIT).
- **Why Not Alternatives**: Unbounded backtracking regexes stall CPUs on adversarial inputs; full parser frameworks are overkill for flat email/slug/header token checks.

```csharp
using System.Text.RegularExpressions;

public static partial class HeaderPatterns
{
    [GeneratedRegex(@"^[a-z0-9][a-z0-9\-]{0,62}$", RegexOptions.NonBacktracking)]
    public static partial Regex Slug();
}
```

### `[+]` BP-04: Enforce Bounded Streaming Buffers & Recursion Depth Caps
- **Why Best Practice**:
  - *Correctness/Concurrency*: Fails deterministically with a structured parse error instead of crashing the process via uncatchable `StackOverflowException`.
  - *Security*: Explicit `MaxBufferedCharacters` and `MaxRecursionDepth` block both OOM and deep-nesting DoS attacks.
  - *Performance/Memory*: Compacting streaming buffers avoid loading multi-hundred-MB payloads into contiguous strings.
  - *Maintainability/AOT*: Centralizes resource limits in options (`StreamParseOptions` / `ParseContext`).
  - *Ops/Licensing/Cost*: Prevents single malformed requests from killing shared worker pods.
- **Why Not Alternatives**: Relying on `try/catch` cannot catch `StackOverflowException` in .NET; unbounded `TextReader.ReadToEnd()` exhausts the Large Object Heap.

```csharp
using System.Runtime.CompilerServices;

public static bool EnterRule(ref int depth, int maxDepth, out string? error)
{
    if (++depth > maxDepth)
    {
        error = $"Maximum parser nesting depth ({maxDepth}) exceeded.";
        return false;
    }
    RuntimeHelpers.EnsureSufficientExecutionStack();
    error = null;
    return true;
}
```

### `[+]` BP-05: Use `ANTLR4` Two-Stage `SLL` (`BailErrorStrategy`) -> `LL` for Complex Grammars
- **Why Best Practice**:
  - *Correctness/Concurrency*: `ALL(*)` handles direct left recursion and context-free grammars accurately; separate Visitor/Listener passes isolate semantic actions.
  - *Security*: Bounding input length and using custom `IAntlrErrorListener` avoids leaking raw input fragments or hanging on ambiguous worst-case inputs.
  - *Performance/Memory*: `PredictionMode.SLL` with `BailErrorStrategy` hits the fast linear path for valid inputs and falls back to full `LL` only on syntax ambiguity/errors.
  - *Maintainability/AOT*: Generates static C# (`netstandard2.0` runtime) suitable for AOT; same `.g4` targets 8+ languages (`Cpp`, `CSharp`, `Go`, `Java`, `JS`, `Python3`, `Swift`, `Dart`).
  - *Ops/Licensing/Cost*: BSD-3-Clause, very active (`antlr/antlr4 @ f78555a`, 2026).
- **Why Not Alternatives**: Running `PredictionMode.LL` unconditionally wastes memory/CPU on the DFA for unambiguous inputs; hand-writing full SQL/language parsers risks subtle spec drift.

### `[+]` BP-06: Catch Left Recursion Statically & Express Precedence with Pratt Loops
- **Why Best Practice**:
  - *Correctness/Concurrency*: Static cycle detection (`LeftRecursionChecker`) fails at startup/test time rather than looping infinitely at runtime.
  - *Security*: Pratt/precedence climbing parses arbitrarily chained operators (`a + b + c + ...`) iteratively in O(n) time without growing recursion depth proportionally.
  - *Performance/Memory*: Eliminates redundant recursive call frames and packrat memo tables for arithmetic/boolean expressions.
  - *Maintainability/AOT*: Declarative precedence levels (`Left`, `Right`, `Prefix`, `Postfix`) remain far clearer than stratified `expr -> term -> factor` grammar boilerplate.
  - *Ops/Licensing/Cost*: Lower debugging burden when evolving expression DSLs.
- **Why Not Alternatives**: Naive LL/PEG left recursion stack-overflows immediately; ad-hoc operator precedence bugs silently compute wrong business rules (`1 + 2 * 3`).

### `[ ]` CP-01: `CSLY` C#-Coded `LL(1)`/`EBNF` + Pratt DSLs
- **Apply Only When**: Building medium-complexity embedded C# DSLs where keeping grammar rules in C# (with i18n `[LexemeLabel]` errors and `[Operation]` Pratt precedence) beats maintaining external `.g4` files.
- **Do NOT Apply When**: Strict Native AOT with zero reflection (unless using codegen mode) or multi-language grammar sharing across Go/TS/Python.
- **Why Conditional**:
  - *Maintainability/Ops*: MIT-licensed, actively maintained (`2026`), ergonomic C#-only workflow.
  - *AOT/Performance*: Runtime builder inspects attributes via reflection; validate AOT compatibility or prefer `Parlot 2.0` `[GenerateParser]` for trimmed/AOT apps.

### `[ ]` CP-02: `Pegasus` (`.peg` -> C#) & `Irony` (C# `LALR(1)`)
- **Apply Only When**: Maintaining existing production systems already built on `.peg` or `Irony` grammars, or prototyping classic left-recursive languages internally.
- **Do NOT Apply When**: Starting greenfield `.NET 10` high-throughput or Native AOT services.
- **Why Conditional**:
  - *Ops/Maintenance*: Both repos are low-maintenance (`Pegasus`: `2023-12-04`; `Irony`: `2024-08-31`) per `INV-009/01`.
  - *Performance/AOT*: `Pegasus` packrat `CacheKey` class adds heap/GC overhead; `Irony` builds `LALR(1)` tables via reflection and emits cryptic SR/RR conflict diagnostics.

### `[+]` BP-07: Isolate `Token()` to Outer Boundaries, Anchor with `.End()`, Use `XOr` Cuts, and Wrap Cycles in `Parse.Ref`
- **Why Best Practice**:
  - *Correctness*: Keeping `.Token()` off inner literal/identifier rules prevents whitespace from leaking inside tokens, `.End()` prevents silent partial-prefix success, and `Parse.Ref(() => ...)` avoids `null` capture in cyclic `static readonly` field graphs (`INV-038/01` P01, `INV-038/02` P05, `INV-038/03` P11).
  - *Maintainability*: Using `XOr` (commit after >= 1 consumed char) with `.Named("label")` produces localized failure expectations instead of backtracking noise (`INV-038/03` P14).

### `[ ]` CP-03: `Sprache` LINQ Combinator DSLs (`SelectMany`, `ChainOperator`, `Commented()`)
- **Apply Only When**: Maintaining or extending existing `Sprache` DSLs (e.g., `Octostache` template substitution) or small internal C# grammars needing monadic `SelectMany` context binding (such as matching paired tags/delimiters).
- **Do NOT Apply When**: Building greenfield high-throughput `.NET 8--10` or Native AOT parsers (`Parlot 2.0` / `Pidgin` / `Superpower` per `BP-01`/`BP-02`), or full programming languages requiring rich trivia/diagnostics (`INV-038/03` P15).
- **Why Conditional**:
  - *Security/AOT*: `Sprache` lacks built-in `MaxRecursionDepth` guards and `Sprache.Calc`/`LinqyCalculator` patterns rely on `Expression.Compile()` and reflection (`INV-038/03`).

## 4. Non-Best-Practices & Anti-Patterns ([-])

### `[-]` AP-01: Runtime `Expression.Compile()` Inside Parsers
- **What It Looks Like**: Compiling parsed ASTs to CLR delegates at runtime via `Expression.Lambda<Func<int>>(body).Compile()` (seen in `Superpower` `IntCalc/Program.cs` L22 and legacy `Parlot 1.x` `release/1.x`).
- **Why It Is a Bad Practice**: Breaks Native AOT and trimming (AOT/Maintainability), adds heavy JIT compilation latency per unique query (Performance), and risks dynamic memory leaks if compiled delegates are not bounded/cached (Security/Memory).
- **Replace With**: Interpret AST nodes directly via a bounded evaluator, or use `Parlot 2.0` `[GenerateParser]` build-time codegen (`BP-01`).

### `[-]` AP-02: Unbounded Streaming Buffers or Packrat Memoization Tables
- **What It Looks Like**: Leaving `Parlot` `StreamParseOptions.MaxBufferedCharacters = int.MaxValue` default, or memoizing every rule/offset unconditionally (`Pegasus` `CacheKey` class).
- **Why It Is a Bad Practice**: A single gigabyte unclosed token or adversarial input causes O(N * R) heap exhaustion and GC thrashing (Security/Memory/Performance).
- **Replace With**: Set tight explicit `MaxBufferedCharacters` and input-byte caps (`BP-04`); avoid packrat memoization on deterministic LL(1)/Pratt grammars.

### `[-]` AP-03: Nested `Try(...)` Combinators (Exponential Backtracking)
- **What It Looks Like**: Wrapping multi-rule alternatives in nested `Try(a).Or(Try(b))` inside `Many(...)` loops.
- **Why It Is a Bad Practice**: Each failure rewinds and reparses overlapping prefixes, turning O(n) input into O(2^n) CPU exhaustion on crafted inputs (Security/Performance).
- **Replace With**: Left-factor shared prefixes so rules commit after 1 token (LL(1)), or tokenize first via `Superpower` (`BP-02`).

### `[-]` AP-04: Unbounded Expensive Evaluation Inside Grammar Actions
- **What It Looks Like**: Evaluating `factorial(n)` directly inside a parser postfix rule without input caps (caught statically in `CSLY` `SimpleExpressionParser.cs` L75-L76, cited in `INV-009/01`).
- **Why It Is a Bad Practice**: Even a tiny 5-byte expression triggers massive CPU/overflow DoS *while parsing* before authorization or quota checks can inspect the AST (Security/Correctness).
- **Replace With**: Parse into a pure AST first, validate bounds/complexity in a separate pass, and enforce explicit execution budgets.

### `[-]` AP-05: Missing `.End()` Anchors, Unwrapped Cyclic `static readonly` Rules, or Pure `Or` Language Scaling
- **What It Looks Like**: Calling `RootRule.Parse(input)` without `.End()`, referencing a forward `static readonly Parser<T>` without `Parse.Ref(() => ...)`, or scaling `Or`-heavy `Sprache` combinators to a full programming language (`INV-038/01` P01, `INV-038/03` P11, P15).
- **Why It Is a Bad Practice**: Trailing garbage succeeds silently, forward references evaluate to `null` at static initialization, and full-language `Or` chains degrade into raw-string fallbacks and ambiguous diagnostics.
- **Replace With**: Always anchor root rules with `.End()`, wrap cyclic references in `Parse.Ref`, use `XOr` for disjoint prefixes, and graduate full languages to `ANTLR4` or `Superpower` (`BP-02`, `BP-05`).

## 5. Production Hardening & Review Checklist

- [ ] Input byte/char limits and token-count caps are enforced before parsing untrusted payloads.
- [ ] Recursive parsers track explicit `maxDepth` AND call `RuntimeHelpers.EnsureSufficientExecutionStack()`.
- [ ] `Parlot` streaming options explicitly override `MaxBufferedCharacters` below `int.MaxValue`.
- [ ] Zero runtime `Expression.Compile()` or `Reflection.Emit` calls exist on AOT or untrusted-input paths.
- [ ] All regex lexers use `[GeneratedRegex]` with `RegexOptions.NonBacktracking` (or explicit timeouts).
- [ ] Combinators restrict `Try(...)` strictly to minimal fixed-length prefixes to prevent exponential backtracking.
- [ ] Grammar actions construct pure ASTs (no side effects, no unbounded math/I/O inside parse rules).
- [ ] Untrusted parser entry points are fuzzed with **SharpFuzz** / **FsCheck**.

## 6. Source Citations

- Methodology: [`../methodology.md`](../../methodology.md)
- Parser Generators (`ALL(*)`, PEG, LL(1), LALR, Pratt): `INV-009/01`
- Parser Combinators & Compiled Parsers: `INV-009/02`
- Sprache Parser Combinators: `INV-038`
- Native AOT & Ecosystem Support: `INV-003/03`
