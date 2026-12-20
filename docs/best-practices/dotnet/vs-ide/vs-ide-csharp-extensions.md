# Visual Studio IDE C# Extensions: Out-of-Proc & Classic VSSDK

| Field | Value |
| --- | --- |
| **Domain** | `visualstudio-ide-extensions` (Domain 28, `INV-035` Doc 1/1) |
| **Target Scope** | **Visual Studio IDE (Pro / Community / Enterprise, Windows, C# ONLY)** -- zero VS Code. Out-of-proc `.NET 8 / 9 / 10` (`VisualStudio.Extensibility`) & classic in-proc `.NET Framework 4.7.2` (`VSSDK` / `CVST`) |
| **Side** | IDE Extension Process / In-Proc `devenv.exe` Package / Roslyn Analyzers |
| **Justification Rubric** | [methodology.md](../../methodology.md) (5-Pillar Rubric) |
| **Primary Evidence** | `INV-035/01` (`P01`--`P14`) |

---

## 1. Context & When to Apply

Use this guide when designing, building, or auditing **Visual Studio IDE C# extensions**. Prefer Microsoft's modern out-of-process **`VisualStudio.Extensibility` SDK (`.NET 8 / 9 / 10`)** for crash isolation, hot-loading, and zero UI-thread blocking. Drop down to hybrid or classic in-process **VSSDK (`.NET Framework 4.7.2`)** with **`Community.VisualStudio.Toolkit` (`CVST`)** only when deep legacy `IVs*`, COM, EnvDTE, or MEF APIs lack out-of-proc equivalents.

**Cap & scope hygiene**: Strictly Visual Studio IDE (zero VS Code). All `.NET` targets stay capped at **`.NET 8 / 9 / 10`** (post-.NET 10 previews excluded). All snippets below are minimal, original C# illustrations.

---

## 2. Decision & Justification Matrix (`[+]` vs. `[ ]` vs. `[-]`)

| ID | Status | Pattern / Decision | Primary Evidence | 5-Pillar Summary (Correctness / Sec / Perf / Maint / Ops) |
| --- | --- | --- | --- | --- |
| `BP-01` | `[+]` | Out-of-proc `VisualStudio.Extensibility` (`[VisualStudioContribution] Extension`) | `P01` (`VSExtensibility`) | Crash/hang isolation, zero UI-thread blocking, hot-loadable `.NET 8/9/10` worker |
| `BP-02` | `[+]` | Standard `IServiceCollection` DI & `ProfferBrokeredService` | `P02` (`ExtensionEntrypoint.cs`) | Idiomatic DI wiring cleanly separating extension services over IPC |
| `BP-03` | `[+]` | Classic `AsyncPackage` + `AllowsBackgroundLoading = true` (`VSSDK001`/`002`/`004`) | `P04` (`VSSDK-Analyzers`) | Eliminates synchronous package load freezes inside `devenv.exe` |
| `BP-04` | `[+]` | Background async tool windows (`VSSDK003`) & `ShowToolWindow` async flow | `P05` (`AsyncToolWindow` sample) | Keeps slow view-model initialization off the VS UI thread |
| `BP-05` | `[+]` | `JoinableTaskFactory`, `SwitchToMainThreadAsync` & `FileAndForget` (`VSSDK005`/`007`) | `P06`, `P08` (`vs-threading`) | Prevents `JTF` deadlocks and logs fire-and-forget faults to telemetry |
| `BP-06` | `[+]` | Null-guarded `GetServiceAsync` (`VSSDK006`) & brokered proxy disposal | `P07` (`MyPackage.cs`) | Prevents NREs and leaks across `ServiceBroker` IPC channels |
| `BP-07` | `[+]` | Enable `VSTHRD001`--`200`, `VSSDK001`--`012` & `CVST001`--`010` as CI errors | `P08`--`P10` (`CVST`, `vs-threading`) | Catches threading, MEF, `DialogPage`, and command bugs at compile time |
| `BP-08` | `[+]` | Narrow `[ProvideAutoLoad]` UIContext rules or on-demand loading (`VSSDK004`/`010`) | `P11` (`VSSDK-Analyzers`) | Protects Visual Studio startup latency for every user |
| `CP-01` | `[ ]` | Hybrid `RequiresInProcessHosting = true` + `ProvideBrokeredServiceHubService` | `P03` (`VSExtensibility`) | Bridges legacy `AsyncPackage`/MEF APIs when out-of-proc APIs are incomplete |
| `CP-02` | `[ ]` | `RemoteUserControl` XAML data-binding vs classic WPF `ToolWindowPane` | Section 2 matrix | Out-of-proc restricts code-behind UI; classic gives full WPF access |
| `AP-01` | `[-]` | Blocking the VS UI thread (sync `Package`, `.Result`/`.Wait()`, `async void`) | `P12` (`VSTHRD002`/`100`, `VSSDK001`) | Freezes VS ("Unresponsive" bar) and triggers classic `JTF` deadlocks |
| `AP-02` | `[-]` | Eager `[ProvideAutoLoad]` on `NoSolution` / shell startup | `P13` (`VSSDK004`/`010`) | Slows VS launch globally even when the user never invokes the extension |
| `AP-03` | `[-]` | Missing `[ComVisible(true)]` on `DialogPage` & uninitialized `CVST` commands | `P14` (`CVST002`/`005`) | Breaks Tools -> Options activation and leaves `.vsct` commands dead |

---

## 3. Recommended Best Practices (`[+]`) & Conditional Patterns (`[ ]`)

### `[+]` BP-01: Out-of-Proc `VisualStudio.Extensibility` Entrypoint (`P01`)

- **Why Best Practice**: Deriving from `Extension` with `[VisualStudioContribution]` runs your extension in an isolated **`.NET 8 / 9 / 10`** worker process. Unhandled crashes cannot bring down `devenv.exe`, UI-thread blocking is impossible across the async JSON-RPC brokered boundary, and extensions install/update without restarting Visual Studio.

### `[+]` BP-02: Standard `IServiceCollection` DI & `ProfferBrokeredService` (`P02`)

- **Why Best Practice**: Register services inside `InitializeServices(IServiceCollection)` using standard `Microsoft.Extensions.DependencyInjection` and expose cross-process contracts via `ProfferBrokeredService(...)` rather than ad-hoc global singletons.

```csharp
// Original minimal out-of-proc VisualStudio.Extensibility entrypoint (.NET 8/9/10)
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.Extensibility;

[VisualStudioContribution]
internal sealed class SampleExtensionEntrypoint : Extension
{
    protected override void InitializeServices(IServiceCollection services)
    {
        services.AddSingleton<ISampleFormatter, SampleFormatter>();
        base.InitializeServices(services);
    }
}
```

### `[+]` BP-03: Classic `AsyncPackage` & `AllowsBackgroundLoading` (`P03`--`P04`)

- **Why Best Practice**: For classic in-proc VSSDK (`.NET Framework 4.7.2`), always derive from **`AsyncPackage`** (`VSSDK001`) and decorate with `[PackageRegistration(UseManagedResourcesOnly = true, AllowsBackgroundLoading = true)]` (`VSSDK002`/`004`). Keep `InitializeAsync` fast and return `Task.CompletedTask` after registering async services.

### `[+]` BP-04: Background Async Tool Windows (`P05`)

- **Why Best Practice**: Implement async tool windows (`VSSDK003`) so slow data loading and view-model construction run off the UI thread before the WPF frame displays.

### `[+]` BP-05: `JoinableTaskFactory`, `SwitchToMainThreadAsync` & `FileAndForget` (`P06`, `P08`)

- **Why Best Practice**: Use the `JoinableTaskContext` singleton (`VSSDK005`) and `ThreadHelper.JoinableTaskFactory.RunAsync` (`VSSDK007`). Call **`await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync(ct)`** (`VSTHRD010`) before touching COM, UI, or `EnvDTE` objects, and route background tasks through `.FileAndForget("Ext/Comp/Op")` so faults log to telemetry.

```csharp
// Original minimal classic VSSDK async command pattern (.NET Framework 4.7.2)
private async Task RunOnUiAsync(CancellationToken ct)
{
    await TaskScheduler.Default;                          // Keep heavy work off UI thread
    var summary = await BuildSummaryAsync(ct).ConfigureAwait(false);
    await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync(ct);
    UpdateStatusBar(summary);                             // Safe COM/UI call
}
```

### `[+]` BP-06: Null-Guarded `GetServiceAsync` & Proxy Disposal (`P07`)

- **Why Best Practice**: Always check `GetServiceAsync` returns for null (`VSSDK006` / `Assumes.NotNull`), pass `this.DisposalToken` to async calls, and dispose brokered service proxies (`(proxy as IDisposable)?.Dispose()`) inside `finally` blocks.

### `[+]` BP-07: Full Analyzer CI Suite (`VSTHRD`, `VSSDK`, `CVST`) (`P08`--`P10`)

- **Why Best Practice**: Enable all three Roslyn analyzer suites as build errors in CI:
  - **`Microsoft.VisualStudio.Threading.Analyzers`** (`VSTHRD001`--`200`): thread-affinity & deadlock prevention.
  - **`Microsoft.VisualStudio.SDK.Analyzers`** (`VSSDK001`--`012`): `AsyncPackage`, auto-load, `JoinableTaskContext`, non-blocking MEF `[ImportingConstructor]` (`VSSDK008`).
  - **`Community.VisualStudio.Toolkit.Analyzers`** (`CVST001`--`010`): interop casts, `[ComVisible(true)]` `DialogPage`, command initialization, and font/color registrations.

### `[+]` BP-08: Narrow `[ProvideAutoLoad]` UIContext Rules (`P11`)

- **Why Best Practice**: Prefer on-demand loading via commands/tool windows. When auto-load is unavoidable, restrict `[ProvideAutoLoad]` strictly to narrow `UIContextRules` GUIDs (`VSSDK004`/`010`).

### `[ ]` CP-01: Hybrid `RequiresInProcessHosting = true` Bridge (`P03`)

- **Apply Only When**: Migrating a classic extension or needing legacy `AsyncPackage`/MEF APIs not yet exposed out-of-proc. Pair `RequiresInProcessHosting = true` with `[ProvideBrokeredServiceHubService]` and keep the in-proc shim as thin as possible.

### `[ ]` CP-02: `RemoteUserControl` vs Classic WPF `ToolWindowPane` (Section 2)

- **Apply Only When**: Choosing UI fidelity -- use `RemoteUserControl` (XAML data-binding over IPC) for new out-of-proc extensions; use classic WPF `ToolWindowPane` only when direct UI code-behind or custom Win32/WPF interop is strictly required.

---

## 4. Non-Best-Practices & Anti-Patterns (`[-]`)

### `[-]` AP-01: Blocking the VS UI Thread (`P12`)

- **What It Looks Like**: Synchronous `Package` base classes, `.Result`/`.Wait()`/`GetAwaiter().GetResult()`, `async void` handlers, or blocking I/O inside MEF constructors (`VSSDK008`).
- **Why It Is a Bad Practice**: Freezes `devenv.exe` ("Unresponsive" yellow bar) and triggers classic `JoinableTaskFactory` deadlocks.
- **Replace With**: Out-of-proc `VisualStudio.Extensibility` (`BP-01`) or `AsyncPackage` + `SwitchToMainThreadAsync` + `VSTHRD` analyzers (`BP-03`, `BP-05`, `BP-07`).

### `[-]` AP-02: Eager Startup `[ProvideAutoLoad]` (`P13`)

- **What It Looks Like**: Decorating packages with `[ProvideAutoLoad(VSConstants.UICONTEXT.NoSolution_string)]` or broad shell-startup contexts.
- **Why It Is a Bad Practice**: Penalizes Visual Studio launch time for every user regardless of whether they use the extension.
- **Replace With**: On-demand loading or narrow `UIContextRules` (`BP-08`).

### `[-]` AP-03: Missing `[ComVisible(true)]` & Uninitialized `CVST` Commands (`P14`)

- **What It Looks Like**: `DialogPage` subclasses omitting `[ComVisible(true)]` or `.vsct` menu commands never wired in `InitializeAsync`.
- **Why It Is a Bad Practice**: Fails Tools -> Options activation (`CVST002`) and leaves dead UI commands (`CVST005`).
- **Replace With**: Enable `Community.VisualStudio.Toolkit.Analyzers` (`CVST001`--`010`) with warnings-as-errors (`BP-07`).

---

## 5. Production Hardening & Review Checklist

- [ ] New extensions default to out-of-proc `VisualStudio.Extensibility` (`.NET 8 / 9 / 10`) (`BP-01`, `BP-02`).
- [ ] In-proc/hybrid shims derive from `AsyncPackage` with `AllowsBackgroundLoading = true` and narrow `UIContextRules` (`BP-03`, `BP-08`, `CP-01`, `AP-02`).
- [ ] `VSTHRD001`--`200`, `VSSDK001`--`012`, and `CVST001`--`010` enabled as build errors (`BP-07`).
- [ ] Zero `.Result`/`.Wait()`/`async void` or blocking MEF constructors; all faults routed through `FileAndForget` (`BP-05`, `AP-01`).
- [ ] `GetServiceAsync` checked for null; brokered proxies disposed in `finally` with `DisposalToken` (`BP-06`).
- [ ] `DialogPage` marked `[ComVisible(true)]`; all `.vsct` commands initialized (`AP-03`).

---

## 6. Source Citations

- Justification rubric: [methodology.md](../../methodology.md)
- Primary static research (`P01`--`P14`): `INV-035/01`
- Upstream provenance: `microsoft/VSExtensibility @ 56c873a` MIT, `VsixCommunity/Community.VisualStudio.Toolkit @ ab19de0` Apache-2.0, `microsoft/vs-threading @ 91c55df` MIT, `microsoft/VSSDK-Analyzers @ e0649fe` MIT, `microsoft/VSSDK-Extensibility-Samples @ 83759e1` MIT
