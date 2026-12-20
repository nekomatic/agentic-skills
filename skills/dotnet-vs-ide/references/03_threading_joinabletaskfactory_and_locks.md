# Threading, JoinableTaskFactory, and Deadlock Prevention

Visual Studio uses a single-threaded apartment (STA) main UI thread combined
with heavy async concurrency. Standard .NET `ConfigureAwait(false)` alone does
not prevent deadlocks when UI-thread code synchronously waits on background
work that needs to marshal back onto the UI thread. **`JoinableTaskFactory`
(JTF)** resolves this by allowing re-entrant ownership transfer across the UI
thread.

## Contents

- [Core JTF Primitives](#core-jtf-primitives)
- [Three Golden Threading Patterns](#three-golden-threading-patterns)
- [Fire-and-Forget and Fault Routing](#fire-and-forget-and-fault-routing)
- [Key VSTHRD Rules](#key-vsthrd-rules)
- [Locking and AsyncLazy](#locking-and-asynclazy)
- [MEF Constructors and Thread Affinity](#mef-constructors-and-thread-affinity)

## Core JTF Primitives

- **`JoinableTaskContext`**: Singleton per host process. Inside Visual Studio,
  obtain it from `ThreadHelper.JoinableTaskContext` or `package.JoinableTaskFactory`
  -- never instantiate `new JoinableTaskContext()` inside a VS extension
  (`VSSDK005`, `VSTHRD115`).
- **`JoinableTaskFactory` (JTF)**: Tracks active async tasks spawned from the
  package or service so `SwitchToMainThreadAsync` can bypass deadlock cycles
  and IDE shutdown can cleanly await or cancel work.
- **`JoinableTaskCollection`**: Groups related background tasks so a service or
  tool window can dispose/join all of them on teardown via
  `await collection.JoinTillEmptyAsync()`.
- **`SwitchToMainThreadAsync(cancellationToken)`**: Must be awaited before
  accessing COM objects, `EnvDTE`, `IVs*` interfaces, WPF UI elements, or
  non-thread-safe shell services (`VSTHRD010`).

## Three Golden Threading Patterns

### 1. Background First, UI Last

```csharp
internal async Task RefreshAsync(CancellationToken ct)
{
    // Hop off the UI thread immediately for I/O or CPU work.
    await TaskScheduler.Default;
    var summary = await ComputeSummaryAsync(ct).ConfigureAwait(false);

    // Hop back to UI thread strictly for the short UI/COM mutation.
    await _jtf.SwitchToMainThreadAsync(ct);
    ApplyToView(summary);
}
```

### 2. Async Command or Event Entry

Never mark event handlers or delegates `async void` (`VSTHRD100`, `VSTHRD101`).
Instead, invoke `JoinableTaskFactory.RunAsync` and chain `.FileAndForget(...)`:

```csharp
private void OnDocumentSaved(object sender, EventArgs e)
{
    _jtf.RunAsync(async () =>
    {
        await RefreshAsync(_disposalToken);
    }).FileAndForget("MyExt/Document/OnSaved");
}
```

### 3. Synchronous Boundary (Last Resort Only)

When a legacy COM interface forces a synchronous signature on the UI thread,
wrap the async call in `_jtf.Run(async () => ...)` rather than `.Result`,
`.Wait()`, or `.GetAwaiter().GetResult()` (`VSTHRD002`). Prefer changing the
caller to `async Task` wherever you control the contract.

## Fire-and-Forget and Fault Routing

- `JoinableTask.FileAndForget(string faultEventName)` prevents unobserved task
  exceptions while logging faults through Visual Studio telemetry (and surfaces
  exceptions cleanly in debug builds).
- In `Community.VisualStudio.Toolkit`, `Task.FireAndForget()` provides a
  lightweight extension for `VS.StatusBar.ShowMessageAsync(...)` and similar
  shell helpers; prefer `JTF.RunAsync(...).FileAndForget("Ext/Comp/Op")` for
  multi-step operations so JTF tracks them through shutdown.
- Never discard a `Task` silently (`_ = DoWorkAsync();` triggers `VSTHRD110`).

## Key VSTHRD Rules

| Rule ID | Summary | Required Action |
| --- | --- | --- |
| `VSTHRD001` | Avoid legacy `Dispatcher.Invoke` / `SynchronizationContext.Post` | Use `await JTF.SwitchToMainThreadAsync(ct)` |
| `VSTHRD002` | Avoid synchronous `.Result` / `.Wait()` / `.GetResult()` | Use `await` or `JTF.Run(...)` at mandatory sync edges |
| `VSTHRD003` | Avoid awaiting foreign `Task` inside `JTF.Run` | Pass task via `JoinableTask` or avoid capturing outer tasks |
| `VSTHRD004` | `SwitchToMainThreadAsync` call must be awaited | Add `await` before touching main-thread APIs |
| `VSTHRD010` | Invoke single-threaded COM/UI types on main thread | Guard method with `ThreadHelper.ThrowIfNotOnUIThread()` or `await SwitchToMainThreadAsync(ct)` |
| `VSTHRD011` | Avoid `Lazy<Task<T>>` | Use `AsyncLazy<T>` initialized with `JTF` |
| `VSTHRD012` | Provide `JoinableTaskFactory` when calling overloads | Always pass the host/package `JTF` instance |
| `VSTHRD100` | Avoid `async void` methods | Return `Task` and launch via `JTF.RunAsync` |
| `VSTHRD101` | Avoid `async void` lambdas | Use synchronous lambda delegating to `JTF.RunAsync` |
| `VSTHRD103` | Call async overloads when already in an async method | Replace sync I/O/wait with `await ...Async(...)` |
| `VSTHRD105` | Avoid `Task.Factory.StartNew` implicit scheduler | Pass `TaskScheduler.Default` or use `Task.Run` |
| `VSTHRD106` | Use `InvokeAsync` for `AsyncEventHandler` events | Avoid manual multicast invocation skipping async waits |
| `VSTHRD110` | Observe result of async calls | `await` or route through `.FileAndForget(...)` |
| `VSTHRD111` | Specify `ConfigureAwait` explicitly in library code | Use `.ConfigureAwait(false)` in non-UI helpers |
| `VSTHRD112` | Implement `System.IAsyncDisposable` | Prefer BCL `IAsyncDisposable` over custom interfaces |
| `VSTHRD200` | Use `Async` suffix on Task-returning methods | Match standard .NET async naming conventions |

## Locking and AsyncLazy

- Never hold a `lock (...)` statement across an `await` (C# forbids it, and
  holding a lock while awaiting `SwitchToMainThreadAsync` causes immediate
  deadlocks).
- Use `AsyncSemaphore` or `AsyncReaderWriterLock` from
  `Microsoft.VisualStudio.Threading` when synchronizing async operations.
- Replace `Lazy<Task<T>>` with `AsyncLazy<T>(factory, _jtf)` (`VSTHRD011`) so
  callers awaiting initialization from the UI thread do not deadlock against
  background creation.

## MEF Constructors and Thread Affinity

`VSSDK008` flags MEF `[ImportingConstructor]` methods that perform main-thread
work or resolve thread-affinitized services directly inside constructors.
Defer heavy initialization or UI-thread calls to an explicit async method run
through `JTF.RunAsync(...).FileAndForget(...)` or `CreatedAsync`.
