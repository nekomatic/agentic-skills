# 03. `taskResult {}` vs `asyncResult {}` & CLR State Machines

Choose the right async railway builder for ASP.NET Core services, Giraffe/Falco
endpoints, C#-facing libraries, and F#-native workflows while avoiding allocation
overhead, cancellation bugs, and fragile custom state machines.

## 1. Default Choice: Hot `taskResult {}`

In ASP.NET Core, Giraffe, Falco, and C#-interop assemblies, default to
`FsToolkit.ErrorHandling`'s **`taskResult {}`**:

- Compiles onto F#'s intrinsic **`[<Struct>] ResumableStateMachine<'Data>`** -- a
  single CLR state-machine frame checking `IsResultError` with zero intermediate
  `Task` continuation wrappers on the happy path.
- Supports `for x in asyncEnumerable do` over `IAsyncEnumerable<'T>` with early
  `Error` exit.
- Interoperates natively with `Task<'T>`, `ValueTask<'T>`, and C# `async`/`await`
  without scheduler transitions.
- **Hot execution model**: A `Task<'T>` starts executing immediately when created.
  Never construct a `taskResult {}` once and expect re-awaiting it to re-run the
  operation.
- **Explicit cancellation**: Hot `Task<'T>` values do not carry an ambient
  cancellation token. Pass **`CancellationToken`** explicitly into every I/O step.

## 2. When to Choose Cold `asyncResult {}`

Reserve cold **`asyncResult {}`** and **`parallelAsyncValidation {}`** for F#-native
workflows where cold `Async<'T>` semantics are genuinely needed:

| Builder | Execution Model | Cancellation | Best Fit |
| --- | --- | --- | --- |
| `taskResult {}` | Hot `ResumableStateMachine` | Explicit `CancellationToken` | ASP.NET Core, Giraffe, Falco, C# APIs, `IAsyncEnumerable<'T>` |
| `asyncResult {}` | Cold deferred description | Ambient `CancellationToken` | Pure F# workflows, deep tail-recursive async loops, retryable specs |
| `parallelAsyncValidation {}` | Cold concurrent `and!` | Ambient `CancellationToken` | Independent F#-native I/O validations run concurrently |

## 3. Resumable State-Machine & Bridging Rules

| Guideline | Rationale |
| --- | --- |
| Reuse `FsToolkit.ErrorHandling` builders | Hand-rolling custom `ResumableCode` hits fragile `FS3513` compiler diagnostics and subtle dynamic fallback costs |
| Avoid `Async.StartAsTask` <-> `Async.AwaitTask` ping-pong | Extra scheduling hops, allocations, and dropped cancellation tokens inside hot loops |
| Pass `CancellationToken` explicitly in `taskResult {}` | Hot `Task<'T>` has no ambient cancellation context |
| Avoid reusing a started `Task` value | Unlike cold `Async<'T>`, a `Task` runs once and caches its completed state |
| Keep `try ... finally` / `use` out of inner per-item loops | Keeps the resumable state machine small and avoids exception-handler overhead |

## 4. Boundary Bridging Pattern

When a pure F# library exposes cold `Async<'T>` internals to an ASP.NET Core or C#
caller, bridge **once** at the outer boundary (passing the request's
`CancellationToken`):

```fsharp
open System.Threading
open System.Threading.Tasks

let runAsTask (ct: CancellationToken) (workflow: Async<Result<'T, 'E>>) : Task<Result<'T, 'E>> =
    Async.StartAsTask(workflow, cancellationToken = ct)
```

Do not call `Async.AwaitTask` back inside that workflow or bounce between `Async` and
`Task` per loop iteration.

## 5. Anti-Patterns

- `[-]` Defaulting ASP.NET Core / Giraffe / Falco request handlers to cold
  `asyncResult {}`, paying unnecessary `Async <-> Task` bridge overhead per request.
- `[-]` Dropping `CancellationToken` when calling database, HTTP, or file I/O inside
  `taskResult {}`.
- `[-]` Calling `Async.StartAsTask` and `Async.AwaitTask` repeatedly inside a hot loop.
- `[-]` Hand-rolling custom `ResumableCode` state machines in application code instead
  of reusing `FsToolkit.ErrorHandling` (risks `FS3513` fallbacks).
- `[-]` Treating a hot `taskResult {}` value as a retryable cold workflow.

## 6. Checklist

- `[+]` ASP.NET Core, Giraffe, Falco, and C# interop layers default to `taskResult {}`.
- `[+]` `CancellationToken` flows explicitly through every async I/O call inside `taskResult {}`.
- `[+]` `asyncResult {}` and `parallelAsyncValidation {}` reserved for ambient-cancellation F# workflows.
- `[+]` `Async <-> Task` bridging happens at most once at the outermost boundary.
- `[+]` Zero hand-rolled `ResumableCode` builders unless maintaining a core CE library.
