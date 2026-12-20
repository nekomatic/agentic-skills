# `CSharpFunctionalExtensions` & `LanguageExt` v5 Pipelines

## Contents

- [1. `CSharpFunctionalExtensions` (`CFE`) Core Types](#1-csharpfunctionalextensions-cfe-core-types)
- [2. `CFE` `BindZip`, `Tap`, `Combine` & LINQ Syntax](#2-cfe-bindzip-tap-combine--linq-syntax)
- [3. `CFE` Async Pipelines & Hardened HTTP Result Wrapper](#3-cfe-async-pipelines--hardened-http-result-wrapper)
- [4. `LanguageExt` v5: `Fin`, `Either` & `Validation`](#4-languageext-v5-fin-either--validation)
- [5. `LanguageExt` v5: `Eff`, `Pipes` & `SourceT<M, A>`](#5-languageext-v5-eff-pipes--sourcetm-a)
- [6. Beta Churn, Native AOT Caveats & Hardening Diffs](#6-beta-churn-native-aot-caveats--hardening-diffs)
- [7. Checklist](#7-checklist)

## 1. `CSharpFunctionalExtensions` (`CFE`) Core Types

Choose `CFE` when object-oriented `.NET` teams want explicit railway-oriented
error handling without adopting higher-kinded FP abstractions.

| Type | Represents | Best Use |
| --- | --- | --- |
| `Result<T, E>` | Value `T` or typed error `E` | Service calls returning typed domain errors |
| `UnitResult<E>` | Success (void) or error `E` | Side-effecting commands |
| `Maybe<T>` | Optional present/absent value | Lookups without `null` drift |

## 2. `CFE` `BindZip`, `Tap`, `Combine` & LINQ Syntax

- **`BindZip`**: Carries both the prior value and newly computed value forward
  as a tuple without mutable outer locals.
- **`Tap`**: Runs logging/telemetry strictly on the success track.
- **`Result.Combine`**: Accumulates all validation failures instead of stopping
  at the first field error.
- **LINQ syntax**: Linear `from... in... select` reads cleanly for multi-step
  synchronous chains.

```csharp
using CSharpFunctionalExtensions;

// BindZip + Tap example (conceptual):
// LoadCustomer(orderId)
//     .BindZip(customer => CreateInvoice(customer, orderId))
//     .Tap(pair => logger.LogInformation("Invoice created for {Id}", pair.First.Id))
//     .Map(pair => new InvoiceDto(pair.Second.Id, pair.First.Name));
```

## 3. `CFE` Async Pipelines & Hardened HTTP Result Wrapper

Keep `CancellationToken` flowing through every async step (`Ensure`, `Bind`,
`Tap`, `OnFailure`, terminal `Finally`). **Never** swallow
`OperationCanceledException` into `Result.Failure(...)`.

When wrapping `HttpResponseMessage` into `Result<T, ApiError>`:
1. Cap error-body read size (avoid unbounded `ReadAsStringAsync()` OOM).
2. Redact raw upstream bodies and stack traces into a safe `ApiError(Status, Code, SafeMessage)` record.
3. Deserialize JSON with source-generated `JsonTypeInfo<T>` for Native AOT.
4. Propagate `CancellationToken` to all stream/JSON reads.

```diff
- try { return Result.Success(await repo.GetAsync(id, ct)); }
- catch (Exception ex) { return Result.Failure<Order>(ex.Message); }
+ try { return Result.Success(await repo.GetAsync(id, ct)); }
+ catch (OperationCanceledException) { throw; }
+ catch (InvalidOperationException) { return Result.Failure<Order>("Order lookup failed."); }
```

## 4. `LanguageExt` v5: `Fin`, `Either` & `Validation`

`LanguageExt` v5 introduces higher-kinded type traits (`K<M, A>`) and modernized
monad transformers (`Fin<A>`, `Either<L, R>`, `Validation<F, A>`).

- **`Fin<A>`**: Value `A` or `Error` (good default replacement for throwing).
- **`Either<L, R>`**: Disjoint left error / right value with explicit custom error types.
- **`Validation<F, A>`**: Applicative error accumulation. **Critical trap**:
  using a custom failure type `CustomErrors` without implementing `Monoid<CustomErrors>`
  compiles cleanly yet throws **`TypeLoadException` at runtime**. Stick to
  built-in `Error` or `Seq<Error>` and cover validation paths with unit tests.

```diff
- // Compiles, yet throws TypeLoadException at runtime if MyErrors lacks Monoid<MyErrors>!
- Validation<MyErrors, Order> v = Validate(cmd);
+ Validation<Error, Order> v = Validate(cmd);
```

## 5. `LanguageExt` v5: `Eff`, `Pipes` & `SourceT<M, A>`

- **`Eff<RT, A>` / `Eff<A>`**: Captures lazy side-effecting computations with
  explicit runtime environments. High learning curve -- only adopt when the whole
  team commits to functional effect systems.
- **`Pipes`**: Composable producer/pipe/consumer streaming DSL.
- **`SourceT<M, A>`**: Asynchronous stream transformer lifting sequences into
  `IO`/`Eff`. Always bound infinite streams with explicit item caps and
  cancellation deadlines, and convert to `IAsyncEnumerable<T>` at ASP.NET Core,
  gRPC, or EF Core boundaries.

| Dimension | `SourceT<M, A>` | BCL `IAsyncEnumerable<T>` |
| --- | --- | --- |
| Ecosystem integration | `LanguageExt` stacks only | Native across ASP.NET Core, gRPC, EF Core |
| Native AOT flag | Not guaranteed (`beta`) | Built-in BCL |
| Learning curve | High (monad transformers) | Low (`await foreach`) |

## 6. Beta Churn, Native AOT Caveats & Hardening Diffs

- `LanguageExt` v5 (`5.0.0-beta-*`) is actively evolving and lacks an
  `IsAotCompatible` flag. Do **not** ship v5 beta packages inside strict Native
  AOT services or leak `LanguageExt` types inside public REST/SDK DTOs.
- Prefer plain `.NET 8--10` primitives (`ErrorOr<T>`, `Dunet` `[Union]`,
  `Channel<T>`, `IAsyncEnumerable<T>`) when team familiarity is mixed or when
  Native AOT trimming is mandatory.
- For reactive streams needing zero-alloc operators, native `TimeProvider`, and
  `OnErrorResume` semantics, `R3` is a lighter MIT alternative to heavy FP
  transformer stacks.

## 7. Checklist

- [ ] `CFE` HTTP wrappers cap body size, redact error payloads, pass `CancellationToken`, and use `JsonTypeInfo<T>`.
- [ ] `OperationCanceledException` is always rethrown rather than converted to `Result.Failure`.
- [ ] `LanguageExt` v5 `Validation<F, A>` uses tested `Error` / `Seq<Error>` (no unverified custom `Monoid<F>`).
- [ ] Public APIs and SDK DTOs expose plain records, never `LanguageExt` or `CFE` beta types.
- [ ] Infinite `SourceT` / `IAsyncEnumerable` streams enforce item caps and cancellation deadlines.
