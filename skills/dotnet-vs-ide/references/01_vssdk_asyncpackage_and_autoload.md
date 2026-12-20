# Classic VSSDK: AsyncPackage, Services, and Auto-Load Rules

Classic in-process Visual Studio extensions register a managed package loaded
by `devenv.exe`. Every package lifecycle choice directly affects Visual Studio
startup time, responsiveness, and stability.

## AsyncPackage vs ToolkitPackage

- Derive every in-proc package from **`AsyncPackage`** (`VSSDK001`) or
  `Community.VisualStudio.Toolkit.ToolkitPackage` (which inherits
  `AsyncPackage` and adds typed helpers such as `RegisterCommandsAsync`,
  `RegisterToolWindows`, and `RegisterFontAndColorProvidersAsync`).
- Always decorate the package class with:
  `[PackageRegistration(UseManagedResourcesOnly = true, AllowsBackgroundLoading = true)]`
  (`VSSDK002` and `VSSDK004`).
- Make the package class `public sealed` with a `[Guid("...")]` attribute so
  Visual Studio COM/pkgdef activation can construct it.
- Keep the package constructor completely empty (no `GetService`, no I/O, no
  event hookups, no WPF instantiation).

## InitializeAsync Execution Flow

`InitializeAsync(CancellationToken cancellationToken, IProgress<ServiceProgressData> progress)`
starts on a **background thread**. Perform non-UI registration before
switching to the main thread:

1. Register background-safe async services with `AddService(...)`.
2. Register tool window factories (`this.RegisterToolWindows()` in CVST).
3. Call `await JoinableTaskFactory.SwitchToMainThreadAsync(cancellationToken)`.
4. Register commands (`await this.RegisterCommandsAsync()` or
   `OleMenuCommandService` wiring), font/color providers, and main-thread
   event listeners.

Avoid holding locks across `SwitchToMainThreadAsync` or performing long disk
or network calls after switching to the main thread.

## Async Service Registration (`AddService`)

Declare services declaratively with `[ProvideService]` and `IsAsyncQueryable = true`
so callers can resolve them asynchronously without blocking the UI thread:

```csharp
[ProvideService(typeof(IMyCoordinator), IsAsyncQueryable = true)]
public sealed class SamplePackage : ToolkitPackage
{
    protected override async Task InitializeAsync(
        CancellationToken cancellationToken,
        IProgress<ServiceProgressData> progress)
    {
        AddService(
            typeof(IMyCoordinator),
            async (container, ct, serviceType) =>
            {
                await TaskScheduler.Default;
                return new MyCoordinator();
            },
            promote: true);

        await JoinableTaskFactory.SwitchToMainThreadAsync(cancellationToken);
        await this.RegisterCommandsAsync();
    }
}
```

Wait until you actually need the service before creating heavy dependencies.
Pass `this.DisposalToken` to any background operation launched during startup
so shutdown cancels cleanly.

## Safe `GetServiceAsync` Consumption

- Prefer `GetServiceAsync(typeof(SService))` (or CVST's
  `Package.GetServiceAsync<TService, TInterface>()`) over synchronous
  `GetService(...)`.
- Always check for `null` (`VSSDK006`). Services can return `null` during IDE
  shutdown, in Minimal/Build Tools SKUs, or when a dependency package failed to
  load. Use `Assumes.Present(service)` only when absence is a fatal bug; use
  graceful fallback + logging for optional services.

## `[ProvideAutoLoad]` and `UIContextRules`

Visual Studio tracks startup-slowing packages via Gold-bar notifications and
the `Manage Performance` dialog.

- **Default: no `[ProvideAutoLoad]` at all.** Menus, commands, tool windows,
  `[ProvideOptionPage]`, and MEF editor exports load your package on demand
  without slowing startup.
- **When auto-load is unavoidable**:
  - Pass `PackageAutoLoadFlags.BackgroundLoad` (`VSSDK004`).
  - Never use `VSConstants.UICONTEXT.NoSolution_string` or
    `ShellInitialized_string` unless the extension provides global shell chrome
    required before any solution exists (`VSSDK010`).
  - Scope activation to the narrowest built-in context (such as
    `SolutionExists_string` or `SolutionHasMultipleProjects_string`) or define
    a custom `[ProvideUIContextRule]` matching a specific file extension or
    project capability:

```csharp
private const string ConfigContextGuid = "7d2b4e5a-1c34-4a9b-8f61-2c0d3e4f5a6b";

[ProvideAutoLoad(ConfigContextGuid, PackageAutoLoadFlags.BackgroundLoad)]
[ProvideUIContextRule(
    ConfigContextGuid,
    name: "HasMyConfigFile",
    expression: "MyConfig",
    termNames: new[] { "MyConfig" },
    termValues: new[] { "HierSingleSelectionName:\\.mycfg$" })]
public sealed class ConfigToolPackage : AsyncPackage
{
}
```

## Checklist

- [ ] Inherits `AsyncPackage` or `ToolkitPackage` (never synchronous `Package`).
- [ ] `AllowsBackgroundLoading = true` present on `[PackageRegistration]`.
- [ ] Empty package constructor; heavy work runs off the main thread.
- [ ] `[ProvideService(..., IsAsyncQueryable = true)]` paired with `AddService`.
- [ ] `[ProvideAutoLoad]` absent or uses `BackgroundLoad` + narrow `UIContext`.
