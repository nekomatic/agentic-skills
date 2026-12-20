# 02 - Sprache Whitespace, Context, `XOr` & Output Targets

Clean whitespace isolation, deterministic choice cuts, root anchoring, and
deliberate output-target selection prevent most subtle bugs in Sprache DSLs.

## 1. Isolating `.Token()` vs `.Text()`

`parser.Token()` consumes leading and trailing `Parse.WhiteSpace.Many()`. Keep
`.Token()` strictly on **punctuation delimiters and outer non-terminals**. Never
apply `.Token()` inside string literal contents, numbers, or identifier character
rules, or internal whitespace will be silently stripped or accepted.

```csharp
using Sprache;

internal static class PairGrammar
{
    // Tight lexical rules: zero .Token() inside
    private static readonly Parser<string> Key = Parse.Letter.AtLeastOnce().Text();
    private static readonly Parser<string> Value = Parse.LetterOrDigit.AtLeastOnce().Text();

    // Structural rule: .Token() on outer boundaries & punctuation
    public static readonly Parser<(string Key, string Value)> Entry =
        from k in Key.Token()
        from eq in Parse.Char('=').Token()
        from v in Value.Token()
        select (k, v);
}
```

## 2. Comments (`CommentParser` & `.Commented()`)

- Instantiate `new CommentParser()` for C-style `//` and `/* */` comments, or
  `new CommentParser("<!--", "-->", "\r\n")` for XML-style comments.
- Attach `.Commented(commentParser)` on statement/node rules to capture
  `LeadingComments` and `TrailingComments` on `ICommented<T>` when building
  formatters, linters, or transpilers that must preserve comments.

## 3. Embedded DSL Boundaries & Keyword Guards

- **Keyword guard**: Suffix every keyword rule with
  `Parse.Not(Parse.LetterOrDigit.Or(Parse.Char('_')))` so `if` cannot
  prefix-match `ifEnabled`.
- **Delimiter disambiguation**: Exclude closing prefixes from opening tags via
  `.Except(...)` (e.g., `Parse.String("#{").Except(Parse.String("#{/"))`).
- **Required separator whitespace**: Enforce `Parse.WhiteSpace.AtLeastOnce()`
  after block keywords (`#{if cond}`) whenever identifiers can abut them.

## 4. Context-Aware Parsing & Source Spans

- **Monadic binding**: `SelectMany` passes parsed values forward, enabling
  dynamic matching (e.g., matching a closing tag name against the parsed
  opening tag name via `where closeName == openName`).
- **Custom lookahead / look-behind**: Inspect `input.Source` at
  `result.Remainder.Position` or `input.Source[input.Position - 1]` inside a
  `Parser<T>` lambda without consuming input when `Preview` or `Not` is not
  enough.
- **Source spans**: Implement `IPositionAware<T>` on AST records and attach
  `.Positioned()` (or `.Span()`) to record `(Position, Line, Column)` for
  diagnostics.

## 5. `XOr` Cut vs `Or` Backtracking & `.End()` Anchoring

- **`Or`** always tries the second branch on failure and merges expectations,
  causing noisy diagnostics and unnecessary backtracking on deep grammars.
- **`XOr`** commits to the first branch as soon as it consumes **at least 1
  character** (`!fr.Remainder.Equals(input)`), surfacing the exact inner error.
- Attach `.Named("expression")` to replace low-level character expectations at
  rule entry.
- **Always anchor root entry points with `.End()`**: without `.End()`,
  `parser.Parse("valid garbage")` succeeds silently on the valid prefix.

```csharp
using Sprache;

internal static class SpracheSafeRunner
{
    public static bool TryParseAll<T>(
        Parser<T> root,
        string input,
        int maxChars,
        out T? value,
        out string error)
    {
        value = default;
        if (input.Length > maxChars)
        {
            error = "INPUT_TOO_LARGE";
            return false;
        }

        var result = root.End().TryParse(input);
        if (result.WasSuccessful)
        {
            value = result.Value;
            error = string.Empty;
            return true;
        }

        error = result.ToString(); // Redact raw excerpts before exposing externally
        return false;
    }
}
```

## 6. Error-Tolerant Continuation (`ContinueMany`)

Template engines that must preserve literal text instead of aborting on the
first malformed tag can use a custom loop that advances past a failed segment
and emits it as a raw literal token, rather than letting a single typo break
rendering.

## 7. Output Targets & Scaling Limits

| Target | Best For | Key Trade-Off |
| --- | --- | --- |
| **Explicit immutable AST / CST** | Template engines, config trees, transpilers | Cacheable, supports visitors, formatting, `IPositionAware<T>`, right-to-left `elseif` desugaring |
| **Direct Data Objects** | Tiny XML/binding markup extensions | Low boilerplate; harder to preserve trivia or spans |
| **`System.Linq.Expression`** | Embedded calculators | Zero intermediate AST, **but `.Compile()` breaks Native AOT** and requires a shared symbol table for variables |

- **Avoid `Sprache.Calc` / `Expression.Compile()` / `typeof(Math).GetMethod(...)`**
  on Native AOT or untrusted-input paths.
- **Bound AST caches**: Use size- and TTL-bounded caches (never an unbounded
  `ConcurrentDictionary<string, Ast>` keyed by raw user templates).
- **Graduation path**: Deeply nested programming languages outgrow pure Sprache;
  graduate them to `Superpower`, `Parlot 2.0`, or `ANTLR4`.
