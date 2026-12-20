# 01. Railway Computation Expressions & Applicative Validation

Design zero-allocation synchronous railway builders (`ResultCE`) and boundary
applicative validation (`ValidationCE`) using F# 8/9/10 compiler features and
`FsToolkit.ErrorHandling` patterns (MIT-licensed upstream conventions).

## 1. Zero-Allocation `ResultCE` with `[<InlineIfLambda>]`

Always mark custom CE builder members (`Bind`, `Return`, `ReturnFrom`, `Delay`, `Run`,
`Combine`, `Zero`, `BindReturn`) as `member inline` and annotate lambda parameters
with `[<InlineIfLambda>]`.

- Without `inline` + `[<InlineIfLambda>]`, every `let!` step allocates an
  `FSharpFunc<_, _>` closure on the managed heap.
- With them, the F# compiler lowers `result { ... }` chains directly into flat
  conditional IL branches with zero delegate allocations.

```fsharp
[<Struct>]
type SyncResultBuilder =
    member inline _.Return(value: 'T) : Result<'T, 'E> = Ok value

    member inline _.ReturnFrom(result: Result<'T, 'E>) : Result<'T, 'E> = result

    member inline _.Bind
        (input: Result<'T, 'E>, [<InlineIfLambda>] binder: 'T -> Result<'U, 'E>)
        : Result<'U, 'E> =
        match input with
        | Ok v -> binder v
        | Error e -> Error e

    member inline _.BindReturn
        (input: Result<'T, 'E>, [<InlineIfLambda>] mapper: 'T -> 'U)
        : Result<'U, 'E> =
        match input with
        | Ok v -> Ok(mapper v)
        | Error e -> Error e

    member inline _.Delay([<InlineIfLambda>] f: unit -> Result<'T, 'E>) : Result<'T, 'E> =
        f ()

    member inline _.Using
        (resource: 'T when 'T :> System.IDisposable, [<InlineIfLambda>] binder: 'T -> Result<'U, 'E>)
        : Result<'U, 'E> =
        try
            binder resource
        finally
            if not (obj.ReferenceEquals(resource, null)) then
                resource.Dispose()
```

### `Using` and `IDisposable` Hygiene

- Guard `resource.Dispose()` with `not (obj.ReferenceEquals(resource, null))` because
  C# interop can still return a `null` `IDisposable` even in non-null-annotated code.
- Keep `Using` scopes outside hot inner loops: `try ... finally` disables certain
  JIT optimizations and wraps the inner binder.

## 2. Applicative `Validation<'T, 'E>` (`and!`) vs Monadic `Bind`

Choose between monadic and applicative composition based on data dependency:

| Form | CE Syntax | Behavior | Use When |
| --- | --- | --- | --- |
| Monadic | `let! a = ...` then `let! b = f a` | Short-circuits on first `Error` | Step 2 depends on step 1's parsed value or performs sequential I/O |
| Applicative | `let! a = ... and! b = ...` (`MergeSources`) | Evaluates all branches and merges every `Error` | HTTP DTO, form, CLI, or config validation where callers need all field errors at once |

### Avoiding `O(N^2)` Error List Concatenation

Left-nested F# singly-linked list concatenation (`errs1 @ errs2`) walks the left list
on every merge. Across thousands of rows in a batch import or large nested payload,
that degrades to `O(N^2)` time and allocates intermediate cons cells.

- For small fixed DTOs (3--10 fields), `list<'E>` is negligible and idiomatic.
- For large batch validations, accumulate errors into a local `ResizeArray<'E>` (or
  prepend in reverse order and call `List.rev` once) and freeze to an immutable array
  or `IReadOnlyList<'E>` at the end of the function:

```fsharp
let validateBatch (validateItem: 'T -> Result<'U, string>) (items: 'T seq) : Result<'U[], string[]> =
    let okItems = ResizeArray<'U>()
    let failures = ResizeArray<string>()

    for item in items do
        match validateItem item with
        | Ok v -> okItems.Add(v)
        | Error err -> failures.Add(err)

    if failures.Count = 0 then
        Ok(okItems.ToArray())
    else
        Error(failures.ToArray())
```

## 3. Low-Priority `Source` Extensions & Operator Quarantine

Two conditional design choices apply when building shared F# libraries:

- **Low-priority `Source` helpers (`[ ]` conditional)**: In `FsToolkit.ErrorHandling`,
  CE `Source` overloads are placed in low-priority `[<AutoOpen>]` modules so inherent
  builder members win without type-annotation noise. Adopt this pattern only in
  reusable CE libraries; application code should stick to the library's built-in
  builders.
- **Quarantine infix operators (`<!>`, `<*>`, `>>=`)**: Do **not** expose custom
  infix operators from `[<AutoOpen>]` root namespaces. Place them inside an opt-in
  `.Operator` namespace or module so mixed F#/C# teams can stick to readable
  `taskResult { let! ... and! ... }` syntax without symbol collisions.

## 4. Anti-Patterns

- `[-]` Defining custom CE `Bind`/`Return`/`Delay` members without `member inline`
  and `[<InlineIfLambda>]` on hot railway paths.
- `[-]` Using monadic `let!` to validate independent HTTP request fields, forcing API
  consumers to fix one field error per round-trip.
- `[-]` Running left-nested `errs1 @ errs2` inside batch loops over thousands of items.
- `[-]` Exporting `<!>`, `<*>`, `>>=` from `[<AutoOpen>]` root modules.
- `[-]` Nesting `use` / `Using` disposable wrappers inside tight per-item inner loops.

## 5. Checklist

- `[+]` Custom synchronous railway combinators are `member inline` with `[<InlineIfLambda>]`.
- `[+]` `Using` guards `Dispose()` with `obj.ReferenceEquals(resource, null)`.
- `[+]` API/form/config boundaries collect independent errors applicatively (`and!`).
- `[+]` Large batch validations accumulate with local `ResizeArray` and freeze to immutable output.
- `[+]` Infix operators are isolated in opt-in `.Operator` modules.
