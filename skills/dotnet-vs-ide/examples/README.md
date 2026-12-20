# Visual Studio IDE Extension Examples (Original Skeletons)

These four minimal, 100% original integration skeletons show how Visual Studio
IDE extension files wire together without external boilerplate. They are
partial references (no `.csproj` or compiled binaries) -- copy the relevant
patterns into a Visual Studio extension host project targeting `net472`/`net48`
(classic in-proc) or `net8.0`/`net9.0`/`net10.0` (out-of-proc).

| Folder | Model | Files | Demonstrates |
| --- | --- | --- | --- |
| `async_package_command/` | Classic VSSDK / CVST (`net472`/`net48`) | `SampleExtensionPackage.cs`, `ShowSummaryCommand.cs`, `VSCommandTable.vsct` | `ToolkitPackage` (`AsyncPackage`), `AllowsBackgroundLoading = true`, `[ProvideService]`, `AddService`, `BaseCommand<T>`, `.vsct` command table |
| `tool_window_mvvm/` | Classic VSSDK / CVST (`net472`/`net48`) | `StatusToolWindow.cs`, `StatusToolWindowControl.xaml`, `StatusToolWindowControl.xaml.cs`, `StatusToolWindowViewModel.cs`, `StatusMessenger.cs` | `BaseToolWindow<T>`, async `CreateAsync`, `Themes.UseVsTheme`, `VsBrushes`, `IDisposable` messenger unsubscribe |
| `out_of_proc_extensibility_command/` | Out-of-Proc (`net8.0`/`net9.0`/`net10.0`) | `TimestampExtension.cs`, `InsertTimestampCommand.cs` | `[VisualStudioContribution]`, `Extension`, `IServiceCollection` DI, `Command`, `ActivationConstraint`, remote `Editor.EditAsync` |
| `jtf_threading_safe/` | Classic VSSDK (`net472`/`net48`) | `DocumentMetricsService.cs`, `BackgroundRefreshCoordinator.cs` | `JoinableTaskFactory`, `AsyncLazy<T>`, `SwitchToMainThreadAsync`, `FileAndForget`, `TaskScheduler.Default`, `IDisposable` |

All C# snippets follow clean hygiene: zero `null!`/`default!`/`!.`, zero
`.Result`/`.Wait()`/`async void`, null-guarded `GetServiceAsync`, explicit
`CancellationToken` propagation, and `internal sealed` defaults (reserving
`public` strictly for VS-activated entrypoints).
