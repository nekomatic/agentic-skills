# 01 - F# FParsec: Precedence, Backtracking & Interop

`FParsec` is an optimized parser combinator library for F# modeled on Haskell's
Parsec. It excels at structured text DSLs, programming languages, and
context-sensitive grammars (such as indentation-scoped blocks) where F#'s
discriminated unions make AST modeling concise and exhaustive.

## 1. Core Combinators & Keyword Boundaries

- Sequences: `>>.` keeps right, `.>>` keeps left, `.>>.` keeps both as a tuple.
- Choices: `<|>` tries the second branch only if the first fails without
  consuming input.
- Descriptive labels: Prefer `many1Satisfy2L` over unlabeled character loops so
  error messages name `"identifier"` instead of raw character classes.
- Keyword guard: Prevent `"if"` from prefix-matching `"iffy"` with
  `notFollowedBy`:

```fsharp
open FParsec

let isIdStart c = isLetter c || c = '_'
let isIdChar c = isLetter c || isDigit c || c = '_'

let pIdentifier : Parser<string, unit> =
    many1Satisfy2L isIdStart isIdChar "identifier"

let pKeyword (word: string) : Parser<unit, unit> =
    pstring word >>. notFollowedBy (satisfy isIdChar) >>. spaces
```

> Always anchor root parsers with `.>> eof` (`pRoot .>> eof`) so trailing
> malformed tokens fail cleanly instead of being silently ignored.

## 2. Recursive Rules & `OperatorPrecedenceParser`

Break circular references with `createParserForwardedToRef<'T, 'State>()`, and
use `OperatorPrecedenceParser` for infix, prefix, and postfix operator tiers
instead of hand-coding precedence climbing:

```fsharp
open FParsec

type Expr =
    | Num of float
    | Neg of Expr
    | Bin of string * Expr * Expr

let pExpr, pExprRef = createParserForwardedToRef<Expr, unit>()

let pAtom : Parser<Expr, unit> =
    (pfloat .>> spaces |>> Num)
    <|> between (pchar '(' >>. spaces) (pchar ')' >>. spaces) pExpr

let opp = OperatorPrecedenceParser<Expr, unit, unit>()
opp.TermParser <- pAtom
opp.AddOperator(InfixOperator("+", spaces, 1, Associativity.Left, fun l r -> Bin("+", l, r)))
opp.AddOperator(InfixOperator("-", spaces, 1, Associativity.Left, fun l r -> Bin("-", l, r)))
opp.AddOperator(InfixOperator("*", spaces, 2, Associativity.Left, fun l r -> Bin("*", l, r)))
opp.AddOperator(InfixOperator("^", spaces, 3, Associativity.Right, fun l r -> Bin("^", l, r)))
opp.AddOperator(PrefixOperator("-", spaces, 4, true, fun x -> Neg x))

pExprRef.Value <- opp.ExpressionParser
let pRoot : Parser<Expr, unit> = spaces >>. pExpr .>> eof
```

## 3. Backtracking Hygiene (`attempt`)

- `attempt p` rewinds the input stream if `p` fails partway through.
- **Keep `attempt` minimal**: Wrap only the shortest discriminating prefix.
  Wrapping large recursive rules inside `attempt` inside `many` or `<|>` causes
  exponential backtracking and hides the real inner syntax error location.
- Prefer left-factoring shared prefixes whenever grammar rules overlap.

## 4. User State & Streaming Inputs

- Thread context-sensitive state (indentation level, symbol tables, **recursion
  depth budget**) cleanly through FParsec's built-in `'UserState` parameter
  using `getUserState` and `updateUserState` -- never mutable global variables.
- Bound recursion depth on untrusted input by incrementing a depth counter in
  user state and returning `fail "maximum nesting depth exceeded"` past the cap.
- For large files or streams, use `runParserOnStream` to avoid loading the
  entire payload into a single managed `string`; still enforce a hard byte cap
  at the stream wrapper.

```fsharp
open FParsec

type DepthState = { Depth: int; MaxDepth: int }

let enterNested (p: Parser<'a, DepthState>) : Parser<'a, DepthState> =
    getUserState >>= fun s ->
        if s.Depth >= s.MaxDepth then
            fail "maximum nesting depth exceeded"
        else
            setUserState { s with Depth = s.Depth + 1 }
            >>. p
            .>> updateUserState (fun st -> { st with Depth = st.Depth - 1 })
```

## 5. Clean C# Interop Facade

Hide FParsec's internal `ParserResult<'T, 'State>` behind an F# module function
returning `Result<'T, string>` (or a redacted error code for untrusted APIs),
and verify input length before invoking `runParserOnString`:

```fsharp
module ExpressionFacade

open FParsec

let tryParseBounded (maxChars: int) (input: string) : Result<Expr, string> =
    if isNull input then Error "input is null"
    elif input.Length > maxChars then Error "input exceeds limit"
    else
        match run pRoot input with
        | Success(ast, _, _) -> Ok ast
        | Failure(msg, _, _) -> Error msg
```

## Operational Notes

- Pair F# AST evaluation with `checked` math (or `Checked.*` operators in F#)
  and explicit AST node/depth caps.
- Test both valid expressions and malformed inputs to verify positional error
  messages point to the exact line/column.
- If your deployment requires strict Native AOT with zero runtime dependency,
  evaluate `Parlot 2.0` `[GenerateParser]` or hand-written C# RD/Pratt.
