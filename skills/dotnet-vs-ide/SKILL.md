---
name: dotnet-vs-ide
description: >-
  Build, debug, and migrate Visual Studio IDE (Community, Pro, Enterprise on
  Windows) extensions in C# across classic in-process VSSDK and
  Community.VisualStudio.Toolkit (.NET Framework 4.7.2/4.8) and modern
  out-of-process VisualStudio.Extensibility (.NET 8/9/10). Covers AsyncPackage,
  ProvideAutoLoad UIContext rules, VSCT command tables, JoinableTaskFactory and
  SwitchToMainThreadAsync, AsyncToolWindow and theme-safe WPF, MEF editor
  taggers, remote Editor snapshots, DialogPage COM visibility, brokered IPC
  services, VSTHRD/VSSDK/CVST analyzers, and VSIX packaging. USE FOR: authoring
  Visual Studio IDE C# extensions, migrating sync Package to AsyncPackage,
  fixing deadlocks or UI hangs, designing hybrid hosting, and shipping VSIX
  artifacts. DO NOT USE FOR: VS Code TypeScript extensions, standalone desktop
  WPF/Avalonia apps, Roslyn code analyzers or source generators, or F#/JVM
  plugin ecosystems.
license: MIT
metadata:
  style: tech
  target-frameworks: "net8.0;net9.0;net10.0;net472;net48"
---

# Visual Studio IDE Extension Development (C#)

This skill provides self-contained engineering guidance for building, debugging,
and modernizing **Visual Studio IDE (Community, Pro, Enterprise on Windows)
extensions in C#** -- strictly **zero VS Code** scope. It spans both the
classic in-process extensibility stack (`VSSDK` and
`Community.VisualStudio.Toolkit` on `.NET Framework 4.7.2`/`4.8`) and the
modern out-of-process **`VisualStudio.Extensibility`** model (`.NET 8`/`9`/`10`,
capped at `.NET <= 10`).

## Version & Extensibility Model Boundary

Visual Studio 2022 (`17.x`) and Visual Studio 2026 (`18.x`) support three
hosting topologies. Choose the highest-isolation model whose public API
surface covers your requirements:

| Topology | Runtime / TFM | Process & Fault Boundary | UI Surface | Recommended Use |
| --- | --- | --- | --- | --- |
| **Out-of-Proc `VisualStudio.Extensibility`** | `.NET 8.0` / `9.0` / `10.0` (excluded: post-.NET 10) | Separate worker process; crash isolated; JSON-RPC IPC | `RemoteUserControl` (XAML data-binding) | Default for new extensions, commands, linters, tool windows |
| **Hybrid (`RequiresInProcessHosting = true`)** | `.NET Framework 4.7.2` / `4.8` + brokered IPC | Partial; thin in-proc shim inside `devenv.exe` | `RemoteUserControl` + legacy WPF | Incremental migration or targeted legacy `IVs*`/MEF bridges |
| **Classic In-Proc `VSSDK` / `CVST`** | `.NET Framework 4.7.2` / `4.8` | Runs inside `devenv.exe`; unhandled fault crashes VS | WPF `ToolWindowPane` / `BaseToolWindow` | Deep editor/MEF/COM/Solution Explorer integration |

Rules across all models:

- Pin out-of-proc target monikers strictly to `net8.0`, `net9.0`, or `net10.0`
  (never post-.NET 10 previews). Classic in-proc projects target `net472` or
  `net48` (VS 2022+ `amd64` / `arm64`).
- Never mix VS Code extension APIs, TypeScript manifests, or webview APIs into
  Visual Studio IDE projects.
- Never suppress `VSTHRD*`, `VSSDK*`, or `CVST*` analyzer warnings without a
  documented justification and owner review.

Read [00_baseline_vs_models_and_tfms.md](references/00_baseline_vs_models_and_tfms.md)
for the complete hosting comparison, Visual Studio version matrix, and NuGet
package baseline.

## How to Use This Skill

1. Confirm the target Visual Studio major version (`17.x` VS 2022 or `18.x`
   VS 2026), hosting model (out-of-proc, hybrid, or classic in-proc), and TFM
   from the `.csproj` and `.vsixmanifest`.
2. Read **Mental Model** below, then open the **single** matching reference file
   from the **Capability Index** before writing or editing code.
3. For complete multi-file feature shapes (command tables, package registration,
   tool window XAML, remote commands, threading coordinators), inspect the
   matching folder under `examples/`.
4. Walk the **Pre-Flight Checklist** before declaring any extension task done.

Do not invent GUIDs, `.vsct` parent IDs, `UIContext` strings, or
`VisualStudio.Extensibility` activation constraint keys. Copy real IDs from the
project's generated `VSCommandTable.cs` / SDK headers, or verify them in Visual
Studio's `.vsct` XML schema validation.

## Mental Model -- Six Invariants You Must Hold

1. **Contracts are declared explicitly.** In classic VSSDK, menus, commands,
   packages, tool windows, option pages, and services are invisible until
   declared in `.vsct` plus `[Provide*]` attributes (`pkgdef`). In
   `VisualStudio.Extensibility`, discovery uses `[VisualStudioContribution]`
   on `Extension`, `Command`, tool windows, and listeners.
2. **AsyncPackage and background loading are mandatory in-proc.** Classic
   packages must inherit `AsyncPackage` (or `ToolkitPackage`) with
   `AllowsBackgroundLoading = true`. Synchronous `Package` subclasses block
   `devenv.exe` startup and fail `VSSDK001`/`VSSDK002`.
3. **UI thread affinity is non-negotiable.** COM interfaces, `EnvDTE`, WPF
   controls, and legacy `IVs*` shell services belong to the main UI thread.
   Heavy I/O, parsing, and computation run on the thread pool (`await
   TaskScheduler.Default` or `.ConfigureAwait(false)`). Always marshal back
   with `await JoinableTaskFactory.SwitchToMainThreadAsync(ct)` before touching
   UI/COM (`VSTHRD010`). Never call `.Result`, `.Wait()`,
   `.GetAwaiter().GetResult()`, or `async void` (`VSTHRD002`/`VSTHRD100`).
4. **Auto-load must be narrow or absent.** Prefer on-demand loading via
   command invocation, tool window activation, or document events. If
   `[ProvideAutoLoad]` is unavoidable, pair `PackageAutoLoadFlags.BackgroundLoad`
   with a specific `[ProvideUIContextRule]` expression -- never eager
   `NoSolution` shell startup (`VSSDK004`/`VSSDK010`).
5. **Service lookups, events, and proxies own deterministic lifetimes.** Always
   null-guard `GetServiceAsync` (`VSSDK006` / `Assumes.NotNull`), pass
   `DisposalToken` into async operations, unsubscribe `VS.Events` / editor text
   view events on close/dispose, and dispose brokered service proxies in
   `finally` or `using` blocks.
6. **Out-of-proc RPC enforces isolation.** `VisualStudio.Extensibility` runs
   outside `devenv.exe` and communicates over async JSON-RPC. Editor edits
   operate against immutable snapshots via `Extensibility.Editor().EditAsync`
   rather than direct mutable WPF buffers; extension faults cannot freeze or
   crash the IDE UI thread.

## Capability Index

Load only the specific reference matching your active task.

- [00_baseline_vs_models_and_tfms.md](references/00_baseline_vs_models_and_tfms.md): Out-of-proc vs hybrid vs classic in-proc comparison, VS 2022/2026 targets, TFM caps, and core NuGet/analyzer packages.
- [01_vssdk_asyncpackage_and_autoload.md](references/01_vssdk_asyncpackage_and_autoload.md): `AsyncPackage` / `ToolkitPackage`, `AllowsBackgroundLoading`, async `AddService`, `ProvideAutoLoad`, and custom `[ProvideUIContextRule]` scoping.
- [02_vssdk_commands_menus_and_vsct.md](references/02_vssdk_commands_menus_and_vsct.md): `OleMenuCommandService`, `BaseCommand<T>`, `.vsct` menus/groups/buttons/placements, `KnownImageIds`, and `CVST005` initialization checks.
- [03_threading_joinabletaskfactory_and_locks.md](references/03_threading_joinabletaskfactory_and_locks.md): `JoinableTaskContext`, `JoinableTaskFactory`, `SwitchToMainThreadAsync`, `AsyncLazy<T>`, `FileAndForget`, and `VSTHRD001`--`200` rules.
- [04_toolwindows_wpf_and_editor_mef.md](references/04_toolwindows_wpf_and_editor_mef.md): `ToolWindowPane`, `IVsAsyncToolWindowFactory`, `BaseToolWindow<T>`, `VsBrushes`/`VsColors` and `Themes.UseVsTheme`, and MEF text view/tagger exports.
- [05_out_of_proc_visual_studio_extensibility.md](references/05_out_of_proc_visual_studio_extensibility.md): `[VisualStudioContribution]`, `Extension`, `InitializeServices(IServiceCollection)`, `Command`, `ActivationConstraint`, remote `Editor` snapshots/edits, and `RemoteUserControl`.
- [06_analyzers_vsthrd_vssdk_cvst.md](references/06_analyzers_vsthrd_vssdk_cvst.md): Exact rule catalogs for `Microsoft.VisualStudio.Threading.Analyzers`, `Microsoft.VisualStudio.SDK.Analyzers` (`VSSDK001`--`010`, `012`), and `Community.VisualStudio.Toolkit.Analyzers` (`CVST001`--`010`).
- [07_style_and_antipatterns.md](references/07_style_and_antipatterns.md): RFC 2119 coding rules, C# hygiene baseline, sync `GetService`, UI-thread blocking, leaked event subscriptions, and Bad -> Good diffs.
- [08_architecture_decisions_and_diagnostics.md](references/08_architecture_decisions_and_diagnostics.md): In-proc vs hybrid vs out-of-proc ADR template, `.vsix` manifest & `VSIXInstaller` failures, and `/RootSuffix Exp` sandbox debugging.
- [09_options_dialogpage_and_profiles.md](references/09_options_dialogpage_and_profiles.md): `DialogPage`, `BaseOptionPage<T>` / `BaseOptionModel<T>`, `[ComVisible(true)]` (`CVST002`), `[ProvideOptionPage]` / `[ProvideProfile]` (`CVST003`/`004`), and fonts/colors attributes (`CVST006`--`010`).
- [10_events_services_and_brokered_ipc.md](references/10_events_services_and_brokered_ipc.md): `VS.Events` subscriptions and disposal, `ProfferBrokeredService`, `ProvideBrokeredServiceHubService` hybrid bridging, and `IServiceBroker` proxy lifetime.
- [11_vsix_packaging_and_release_checks.md](references/11_vsix_packaging_and_release_checks.md): `source.extension.vsixmanifest`, `InstallationTarget`, `amd64`/`arm64` prerequisites, signing, hot-load vs restart install, and CI checks.

## Pre-Flight Checklist

Walk through every applicable item before finishing a Visual Studio IDE
extension change:

- [ ] Target host confirmed strictly as Visual Studio IDE (Windows, C#); zero VS Code APIs or TypeScript files.
- [ ] TFMs stay within `net8.0`/`net9.0`/`net10.0` (out-of-proc) or `net472`/`net48` (classic in-proc); zero post-.NET 10 previews.
- [ ] Classic packages derive from `AsyncPackage` / `ToolkitPackage` with `[PackageRegistration(UseManagedResourcesOnly = true, AllowsBackgroundLoading = true)]`.
- [ ] Zero `.Result`, `.Wait()`, `.GetAwaiter().GetResult()`, or `async void` methods; fire-and-forget paths call `.FileAndForget("Ext/Comp/Op")`.
- [ ] Every COM, `EnvDTE`, WPF, or shell UI call follows `await JoinableTaskFactory.SwitchToMainThreadAsync(ct)`.
- [ ] No eager `[ProvideAutoLoad]` on `NoSolution` / shell startup; any auto-load uses `PackageAutoLoadFlags.BackgroundLoad` and narrow `UIContextRules`.
- [ ] Every `GetServiceAsync` result is null-guarded; every brokered proxy is disposed deterministically; every event subscription unsubscribes on dispose/close.
- [ ] Every `DialogPage` / `BaseOptionPage<T>` subclass has `[ComVisible(true)]`; every `.vsct` command is registered in `InitializeAsync`.
- [ ] Tool window WPF controls use `toolkit:Themes.UseVsTheme="True"` or `DynamicResource` `VsBrushes`/`VsColors` (no hardcoded light/dark colors).
- [ ] `VSTHRD`, `VSSDK`, and `CVST` Roslyn analyzers are referenced and pass with zero unapproved suppressions.
- [ ] C# code contains zero unflagged `null!`, `default!`, or `!.`, uses `internal sealed` by default (except VS/MEF/COM activation types), and keeps DTOs immutable.
- [ ] Extension loads cleanly in the Experimental Instance (`devenv.exe /RootSuffix Exp`) or via out-of-proc host without errors in ActivityLog.

## Conventions Used Across This Skill

- **In-Proc vs Out-of-Proc**: "In-proc" runs inside `devenv.exe` on
  `.NET Framework 4.7.2`/`4.8` (`VSSDK` / `CVST`); "out-of-proc" runs in an
  isolated worker process on `.NET 8`/`9`/`10` (`VisualStudio.Extensibility`).
- **JTF**: `Microsoft.VisualStudio.Threading.JoinableTaskFactory`, obtained
  from `AsyncPackage.JoinableTaskFactory` or `ThreadHelper.JoinableTaskContext`.
- **CVST**: `Community.VisualStudio.Toolkit` (`ToolkitPackage`, `BaseCommand<T>`,
  `BaseToolWindow<T>`, `BaseOptionPage<T>`, `VS.*` typed shell helpers).
- **VSCT**: Visual Studio Command Table XML compiled into `Menus.ctmenu`.

## Where to Look Inside This Skill

- `references/` -- 12 capability-indexed deep dives (`00_` through `11_`).
- `examples/README.md` -- overview of the 4 original integration skeletons.
- `examples/async_package_command/` -- `AsyncPackage` + `BaseCommand<T>` + `.vsct` command table skeleton.
- `examples/tool_window_mvvm/` -- `BaseToolWindow<T>` + theme-safe XAML + view model + async messenger.
- `examples/out_of_proc_extensibility_command/` -- `[VisualStudioContribution]` `Extension` + `Command` + remote `Editor.EditAsync` on `.NET 8`.
- `examples/jtf_threading_safe/` -- `JoinableTaskFactory` + `SwitchToMainThreadAsync` + `VSTHRD`-clean background task coordinator.

These examples are original partial integration skeletons inspired by public
Visual Studio extensibility contracts; do not claim compilation or IDE
execution without building and running in a Visual Studio host project.
