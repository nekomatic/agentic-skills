# Roslyn Analyzer Triad: VSTHRD, VSSDK, and CVST

Compile-time Roslyn analyzers catch threading deadlocks, synchronous package
loads, missing COM attributes, and uninitialized commands before Visual Studio
ever loads your `.vsix`. Enable all relevant analyzer packages and promote
high-signal rules to errors in CI (`Directory.Build.props` or `.editorconfig`).

## Contents

- [MSBuild Configuration](#msbuild-configuration)
- [`Microsoft.VisualStudio.Threading.Analyzers` (`VSTHRD`)](#microsoftvisualstudiothreadinganalyzers-vsthrd)
- [`Microsoft.VisualStudio.SDK.Analyzers` (`VSSDK`)](#microsoftvisualstudiosdkanalyzers-vssdk)
- [`Community.VisualStudio.Toolkit.Analyzers` (`CVST`)](#communityvisualstudiotoolkitanalyzers-cvst)
- [Suppression Governance](#suppression-governance)

## MSBuild Configuration

```xml
<PropertyGroup>
  <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
  <AnalysisLevel>latest-recommended</AnalysisLevel>
</PropertyGroup>
<ItemGroup>
  <PackageReference Include="Microsoft.VisualStudio.Threading.Analyzers" Version="17.*" PrivateAssets="all" />
  <PackageReference Include="Microsoft.VisualStudio.SDK.Analyzers" Version="17.*" PrivateAssets="all" />
  <PackageReference Include="Community.VisualStudio.Toolkit.Analyzers" Version="1.*" PrivateAssets="all" />
</ItemGroup>
```

Out-of-proc `VisualStudio.Extensibility` projects always benefit from
`Microsoft.VisualStudio.Threading.Analyzers`; classic in-proc and hybrid
projects require all three packages.

## `Microsoft.VisualStudio.Threading.Analyzers` (`VSTHRD`)

| Rule ID | Defect Caught | Preferred Fix |
| --- | --- | --- |
| `VSTHRD001` | Legacy `Dispatcher.Invoke` / `SynchronizationContext` marshaling | `await JTF.SwitchToMainThreadAsync(ct)` |
| `VSTHRD002` | Sync-over-async (`.Result`, `.Wait()`, `.GetResult()`) | `await` or `JTF.Run(...)` at sync edges |
| `VSTHRD003` | Awaiting foreign `Task` inside `JTF.Run` | Pass `JoinableTask` or restructure ownership |
| `VSTHRD004` | Unawaited `SwitchToMainThreadAsync` | Add `await` before main-thread calls |
| `VSTHRD010` | Single-threaded COM/UI call without UI-thread guard | `ThrowIfNotOnUIThread()` or `SwitchToMainThreadAsync` |
| `VSTHRD011` | `Lazy<Task<T>>` deadlock risk | `AsyncLazy<T>` constructed with `JTF` |
| `VSTHRD012` | Missing explicit `JoinableTaskFactory` argument | Pass the package/host `JTF` |
| `VSTHRD100` | `async void` method | Return `Task`; invoke via `JTF.RunAsync` |
| `VSTHRD101` | `async void` lambda / delegate | Sync lambda delegating to `JTF.RunAsync` + `FileAndForget` |
| `VSTHRD102` | Sync call wrapping async work internally | Expose an async overload (`*Async`) |
| `VSTHRD103` | Sync overload called inside async method | Call the async overload with `await` |
| `VSTHRD104` | Async work offered behind sync `JTF.Run` API | Provide an async API surface |
| `VSTHRD105` | `Task.Factory.StartNew` without explicit scheduler | Pass `TaskScheduler.Default` or use `Task.Run` |
| `VSTHRD106` | Manual invocation of `AsyncEventHandler` | Use `.InvokeAsync(...)` |
| `VSTHRD107` | Awaiting inside `using` on `AsyncSemaphore` lock | Capture releaser correctly |
| `VSTHRD108` | Conditional `VerifyOnUIThread` misuse | Use unconditional thread assertions |
| `VSTHRD109` | `ThreadHelper.ThrowIfNotOnUIThread` in async method | Use `await SwitchToMainThreadAsync(ct)` |
| `VSTHRD110` | Unobserved `Task`-returning call | `await` or `.FileAndForget(...)` |
| `VSTHRD111` | Missing `ConfigureAwait` in library helper | Specify `.ConfigureAwait(false)` explicitly |
| `VSTHRD112` | Custom `IAsyncDisposable` instead of BCL interface | Implement `System.IAsyncDisposable` |
| `VSTHRD113` | Checking custom async dispose instead of BCL | Check `System.IAsyncDisposable` |
| `VSTHRD114` | Returning `null` from a `Task`-returning method | Return `Task.CompletedTask` or `Task.FromResult` |
| `VSTHRD115` | `new JoinableTaskContext(null, ...)` misuse | Use host `ThreadHelper.JoinableTaskContext` |
| `VSTHRD200` | Missing `Async` suffix on Task-returning methods | Add `Async` suffix per .NET conventions |

## `Microsoft.VisualStudio.SDK.Analyzers` (`VSSDK`)

Note: there is no `VSSDK011` rule in the SDK analyzer suite; active rules are
`VSSDK001`--`VSSDK010` and `VSSDK012`.

| Rule ID | Defect Caught | Preferred Fix |
| --- | --- | --- |
| `VSSDK001` | Deriving from synchronous `Package` | Derive from `AsyncPackage` / `ToolkitPackage` |
| `VSSDK002` | `[PackageRegistration]` does not match base type | Set `AllowsBackgroundLoading = true` |
| `VSSDK003` | Tool window missing async factory support | Implement `IVsAsyncToolWindowFactory` or `BaseToolWindow<T>` |
| `VSSDK004` | `[ProvideAutoLoad]` missing `BackgroundLoad` flag | Add `PackageAutoLoadFlags.BackgroundLoad` |
| `VSSDK005` | Instantiating `new JoinableTaskContext()` | Reuse `ThreadHelper.JoinableTaskContext` |
| `VSSDK006` | `GetServiceAsync` / `GetService` used without null check | Guard for `null` or `Assumes.Present` |
| `VSSDK007` | Using `ThreadHelper.JoinableTaskFactory.RunAsync` improperly | Pass `JoinableTaskFactory` / handle exceptions with `FileAndForget` |
| `VSSDK008` | Thread-affinitized service accessed in MEF constructor | Defer UI/COM work out of `[ImportingConstructor]` |
| `VSSDK009` | Legacy `VsTaskRunContext` usage | Use `SwitchToMainThreadAsync` / `TaskScheduler.Default` |
| `VSSDK010` | Unnecessary `[ProvideAutoLoad]` attribute | Remove or narrow via `[ProvideUIContextRule]` |
| `VSSDK012` | Outdated `VisualStudioServices` version reference | Upgrade to latest compatible VS services constant |

## `Community.VisualStudio.Toolkit.Analyzers` (`CVST`)

| Rule ID | Defect Caught | Preferred Fix |
| --- | --- | --- |
| `CVST001` | Incorrectly casting interop services | Use typed `VS.*` / `GetServiceAsync<S, I>` APIs |
| `CVST002` | `DialogPage` / `BaseOptionPage` missing `[ComVisible(true)]` | Add `[ComVisible(true)]` to options page class |
| `CVST003` | Wrong type passed to `[ProvideOptionPage]` | Reference the `DialogPage`/`BaseOptionPage<T>` type |
| `CVST004` | Wrong type passed to `[ProvideProfile]` | Reference the `DialogPage`/`BaseOptionPage<T>` type |
| `CVST005` | Commands declared with `[Command]` never initialized | Call `await this.RegisterCommandsAsync();` in `InitializeAsync` |
| `CVST006` | Font/Color provider missing `[Guid]` | Add stable `[Guid("...")]` attribute |
| `CVST007` | Font/Color category missing `[Guid]` | Add stable `[Guid("...")]` attribute |
| `CVST008` | Font/Color category missing provider reference | Associate category with its provider |
| `CVST009` | Missing `[ProvideFontsAndColors]` on package | Register provider attribute on `ToolkitPackage` |
| `CVST010` | Forgot `RegisterFontAndColorProvidersAsync()` | Call registration in `InitializeAsync` on main thread |

## Suppression Governance

- Never blanket-disable `VSTHRD*`, `VSSDK*`, or `CVST*` in `.editorconfig` or
  `.csproj` `<NoWarn>`.
- Inline `#pragma warning disable` suppressions must include a concise comment
  explaining the exact host constraint and a corresponding `#pragma warning restore`.
- Review every suppression explicitly during PR review.
