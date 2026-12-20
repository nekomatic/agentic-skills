# Functional Core, `ErrorOr<T>`, `Dunet` Unions & Custom LINQ Monads

## Contents

- [1. Functional Core / Imperative Shell Style](#1-functional-core--imperative-shell-style)
- [2. `ErrorOr<T>` Struct & Categorized `ErrorType`](#2-errorort-struct--categorized-errortype)
- [3. `ErrorOr` Railway Composition & `ProblemDetails`](#3-erroror-railway-composition--problemdetails)
- [4. `Dunet` Exhaustive `[Union]` Records & Generics](#4-dunet-exhaustive-union-records--generics)
- [5. `Dunet` HTTP Results, `Option<T>` & AST Serialization](#5-dunet-http-results-optiont--ast-serialization)
- [6. Choosing Between `ErrorOr`, `Dunet`, `OneOf` & `FluentResults`](#6-choosing-between-erroror-dunet-oneof--fluentresults)
- [7. Custom Monadic LINQ Query Comprehension API](#7-custom-monadic-linq-query-comprehension-api)
- [8. Checklist](#8-checklist)

## 1. Functional Core / Imperative Shell Style

Separate deterministic domain decisions from side-effecting I/O:
- **Functional Core**: Static or pure instance methods taking validated value
  objects and explicit inputs (including `DateTimeOffset nowUtc` or `Instant`).
  Zero DB/HTTP/clock/RNG calls; returns immutable records or discriminated
  unions.
- **Imperative Shell**: Thin handlers, Minimal API endpoints, or worker loops
  that load state, pass `CancellationToken`, invoke the core, persist outcomes,
  and translate domain failures to HTTP `ProblemDetails` or exit codes.

```csharp
internal readonly record struct NonEmptySku
{
    public string Value { get; }
    private NonEmptySku(string value) => Value = value;

    public static bool TryParse(ReadOnlySpan<char> raw, out NonEmptySku sku)
    {
        ReadOnlySpan<char> trimmed = raw.Trim();
        if (!trimmed.IsEmpty && trimmed.Length <= 32)
        {
            sku = new NonEmptySku(trimmed.ToString().ToUpperInvariant());
            return true;
        }

        sku = default;
        return false;
    }
}
```

## 2. `ErrorOr<T>` Struct & Categorized `ErrorType`

`ErrorOr<T>` is a `readonly record struct` wrapping either a value `T` or a list
of typed `Error` values. It eliminates stack-trace-capturing exceptions for
expected domain failures.

| `ErrorOr.ErrorType` | Factory Method | HTTP Status |
| --- | --- | --- |
| `ErrorType.Validation` | `Error.Validation(code, desc)` | `400 Bad Request` (`ValidationProblem`) |
| `ErrorType.Unauthorized` | `Error.Unauthorized(code, desc)` | `401 Unauthorized` |
| `ErrorType.Forbidden` | `Error.Forbidden(code, desc)` | `403 Forbidden` |
| `ErrorType.NotFound` | `Error.NotFound(code, desc)` | `404 Not Found` |
| `ErrorType.Conflict` | `Error.Conflict(code, desc)` | `409 Conflict` |
| `ErrorType.Failure` / `Unexpected` | `Error.Failure` / `Error.Unexpected` | `500 Internal Server Error` (sanitized) |

Rules:
- Use stable dot-separated error codes (`"Order.NotFound"`, `"Sku.TooLong"`).
- Return `ErrorOr<Success>`, `ErrorOr<Deleted>`, or `ErrorOr<Updated>` for void
  commands.
- Return `List<Error>` implicitly when accumulating multiple independent
  validation errors in one pass.
- **Never** read `.Value` or `.FirstError` without checking `IsError` first --
  prefer `.Match(...)` or `.Switch(...)`.

## 3. `ErrorOr` Railway Composition & `ProblemDetails`

Chain multi-step workflows with `Then`/`ThenAsync`, `ThenDo`/`ThenDoAsync` (side
effects keeping the value), `FailIf`/`FailIfAsync` (domain guards),
`Else`/`ElseAsync` (error recovery/remapping), and terminal `Match`/`Switch`.

```csharp
using ErrorOr;

// Conceptual pipeline:
// await ValidateAsync(cmd, ct)
//     .ThenAsync(valid => ReserveInventoryAsync(valid, ct))
//     .FailIf(r => r.Total <= 0m, Error.Validation("Order.InvalidTotal", "Total must be positive."))
//     .ThenAsync(r => ChargeAsync(r, ct))
//     .Match(
//         receipt => TypedResults.Created($"/orders/{receipt.Id}", receipt),
//         ToProblem);
```

When mapping `List<Error>` to RFC 9457 `ProblemDetails`:
- If all errors are `ErrorType.Validation`, emit `ValidationProblem` grouping
  by `error.Code` (or field metadata).
- Map single `NotFound`/`Conflict`/`Unauthorized`/`Forbidden` cleanly.
- Strip internal diagnostic details for `Failure`/`Unexpected` outside
  Development and include the W3C `traceId`.

## 4. `Dunet` Exhaustive `[Union]` Records & Generics

`Dunet` generates closed discriminated union hierarchies and exhaustive `Match`
methods at compile time with zero runtime reflection (Native AOT-safe).

```csharp
using Dunet;

[Union]
internal partial record PaymentOutcome
{
    partial record Authorized(string AuthCode, decimal Amount);
    partial record Declined(string ReasonCode);
    partial record RateLimited(TimeSpan RetryAfter);
}

// Always match exhaustively without `_ =>` so adding a new case breaks the build!
internal static string Describe(PaymentOutcome outcome) =>
    outcome.Match(
        authorized => $"ok:{authorized.AuthCode}",
        declined => $"declined:{declined.ReasonCode}",
        rateLimited => $"retry:{rateLimited.RetryAfter.TotalSeconds:F0}s");
```

Generics are supported (`[Union] internal partial record Option<T> { partial record Some(T Value); partial record None(); }`). Keep union variants immutable and avoid
mutable `List<T>` properties inside variant records.

## 5. `Dunet` HTTP Results, `Option<T>` & AST Serialization

- **HTTP client outcomes**: Model typed upstream results as `[Union]` records
  (`Ok(T Payload)`, `NotFound()`, `Unauthorized()`, `RateLimited(TimeSpan)`,
  `UpstreamError(int StatusCode)`) instead of leaking `HttpResponseMessage` or
  throwing `HttpRequestException` for expected `404`/`429` states.
- **AST & visitors**: Replace verbose classic GoF Visitor double-dispatch
  hierarchies with `[Union]` records plus exhaustive `Match` expressions.
- **Serialization**: System.Text.Json polymorphic serialization requires
  explicit `[JsonDerivedType]` metadata on the base contract (or mapping to a
  plain versioned DTO at the wire boundary) so Native AOT stays free of dynamic
  type discovery.

## 6. Choosing Between `ErrorOr`, `Dunet`, `OneOf` & `FluentResults`

| Library | Shape | Exhaustive `Match` | Native AOT | Best Fit |
| --- | --- | --- | --- | --- |
| `ErrorOr` | `readonly record struct` + `List<Error>` | Via `.Match` | Yes | Command/query handlers, HTTP APIs |
| `Dunet` | Source-gen sealed record `[Union]` | Compile-time | Yes | Domain states, HTTP clients, ASTs |
| `OneOf` | Generic `OneOf<T0, T1, ...>` | Compile-time | Yes | Quick ad-hoc closed return unions |
| `FluentResults` | `Result<T>` class + metadata lists | Runtime `IsSuccess` | Check trimming | Rich diagnostic metadata chains |
| Custom `AppResult<T, E>` | Own `readonly record struct` + LINQ | Optional | Yes | Zero-dependency internal core |

Pick **one** result wrapper convention per domain module -- mixing `ErrorOr`,
`OneOf`, `FluentResults`, and `Result<T, E>` inside the same layer creates
conversion noise.

## 7. Custom Monadic LINQ Query Comprehension API

To enable C# LINQ query comprehension (`from a in ... from b in ... let c = ... select ...`)
on a custom `Result`/`Outcome` type, the compiler requires:

1. `Select<T, TResult>(Func<T, TResult> selector)` (functor map).
2. **3-argument `SelectMany<T, TMid, TResult>(Func<T, AppResult<TMid, TError>> bind, Func<T, TMid, TResult> project)`** -- required for multiple `from` clauses and `let` bindings. (2-arg `SelectMany` alone fails to compile!)
3. `Where<T>(Func<T, bool> predicate)` **only** when a real domain failure/empty
   identity exists -- never fabricate `default!` for a generic `TError`.
4. Async `Task<...>` / `ValueTask<...>` overloads using `.ConfigureAwait(false)`
   and passing `CancellationToken` explicitly without `.Result` blocking.

```csharp
internal readonly record struct AppResult<T, TError>
{
    public bool IsSuccess { get; }
    private readonly T? _value;
    private readonly TError? _error;

    private AppResult(bool isSuccess, T? value, TError? error)
    {
        IsSuccess = isSuccess;
        _value = value;
        _error = error;
    }

    public static AppResult<T, TError> Ok(T value) => new(true, value, default);
    public static AppResult<T, TError> Fail(TError error) => new(false, default, error);

    public TResult Match<TResult>(Func<T, TResult> onOk, Func<TError, TResult> onFail) =>
        IsSuccess && _value is not null
            ? onOk(_value)
            : onFail(_error is not null ? _error : throw new InvalidOperationException("Unset error state."));
}
```

Performance trade-off: multi-`from` queries synthesize anonymous transparent
identifier closures (`<>h__TransparentIdentifier`). In nanosecond hot loops,
prefer explicit `if (!r.IsSuccess)` early returns.

## 8. Checklist

- [ ] Domain logic stays pure (explicit timestamps, zero I/O).
- [ ] `ErrorOr<T>` callers use `.Match(...)` / `IsError`, never blind `.Value`.
- [ ] `Dunet` union matches omit catch-all `_ =>` arms.
- [ ] Custom LINQ monads implement `Select` and 3-arg `SelectMany(bind, project)` with zero `default!`.
- [ ] One consistent result wrapper used per module/bounded context.
