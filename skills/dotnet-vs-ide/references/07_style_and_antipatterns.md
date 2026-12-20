# Style Rules, C# Hygiene, and Bad -> Good Anti-Patterns

Apply these RFC 2119 rules (`MUST`, `MUST NOT`, `SHOULD`) across all Visual
Studio IDE C# extensions.

## Normative Rules (RFC 2119)

1. **Out-of-Proc First**: New extensions **SHOULD** target out-of-proc
   `VisualStudio.Extensibility` (`net8.0`/`net9.0`/`net10.0`) unless legacy
   `IVs*`/COM/MEF/`EnvDTE` APIs are required.
2. **AsyncPackage Baseline**: Classic in-proc packages **MUST** inherit
   `AsyncPackage` (or `ToolkitPackage`) with `AllowsBackgroundLoading = true`.
3. **Zero UI-Thread Blocking**: Code **MUST NOT** call `.Result`, `.Wait()`,
   `.GetAwaiter().GetResult()`, or declare `async void` methods/lambdas.
4. **Main-Thread Marshaling**: Code **MUST** `await SwitchToMainThreadAsync(ct)`
   before touching COM, `EnvDTE`, `IVs*`, or WPF UI controls.
5. **Narrow Auto-Load**: Extensions **MUST NOT** use `[ProvideAutoLoad]` with
   `NoSolution_string` or eager shell-startup contexts.
6. **Null-Guarded Services**: Every `GetServiceAsync` result **MUST** be
   checked for `null` before dereferencing or casting.
7. **Deterministic Disposal**: Event subscriptions (`VS.Events`, `IWpfTextView`,
   `ITextBuffer`) and brokered IPC proxies **MUST** be unsubscribed/disposed.
8. **Options & Commands**: Every `DialogPage` / `BaseOptionPage<T>` **MUST**
   carry `[ComVisible(true)]`, and every CVST command **MUST** be initialized via
   `RegisterCommandsAsync()`.
9. **Theme-Safe UI**: WPF tool windows **MUST** use `toolkit:Themes.UseVsTheme`
   or `DynamicResource` `VsBrushes`/`VsColors`, never hardcoded colors.
10. **C# Hygiene**: Code **MUST NOT** contain unflagged `null!`, `default!`, or
    `!.` suppressions. Helper services and commands **SHOULD** be
    `internal sealed` (reserving `public` for VS/COM/MEF activation types).
    DTOs and IPC payloads **SHOULD** be immutable `sealed record` or
    `readonly record struct` types.

## Bad -> Good Refactoring Diffs

### 1. Synchronous `GetService` + `.Result` Block

```diff
- public sealed class LegacyPackage : Package
- {
-     protected override void Initialize()
-     {
-         var dte = (DTE2)GetService(typeof(DTE));
-         var text = ComputeAsync().Result;
-         dte.StatusBar.Text = text;
-     }
- }
+ [PackageRegistration(UseManagedResourcesOnly = true, AllowsBackgroundLoading = true)]
+ [Guid(PackageGuids.ExtensionString)]
+ public sealed class ModernPackage : AsyncPackage
+ {
+     protected override async Task InitializeAsync(
+         CancellationToken cancellationToken,
+         IProgress<ServiceProgressData> progress)
+     {
+         await TaskScheduler.Default;
+         var text = await ComputeAsync(cancellationToken).ConfigureAwait(false);
+         await JoinableTaskFactory.SwitchToMainThreadAsync(cancellationToken);
+         if (await GetServiceAsync(typeof(DTE)) is DTE2 dte)
+         {
+             dte.StatusBar.Text = text;
+         }
+     }
+ }
```

### 2. `async void` Command Handler vs `JTF.RunAsync` + `FileAndForget`

```diff
- private async void OnMenuClicked(object sender, EventArgs e)
- {
-     await RunWorkAsync();
- }
+ private void OnMenuClicked(object sender, EventArgs e)
+ {
+     _package.JoinableTaskFactory
+         .RunAsync(() => RunWorkAsync(_package.DisposalToken))
+         .FileAndForget("MyExt/Menu/OnClicked");
+ }
```

### 3. Leaked Editor Event Subscription

```diff
- public void Attach(IWpfTextView view)
- {
-     view.LayoutChanged += OnLayoutChanged;
- }
+ public sealed class ViewTracker : IDisposable
+ {
+     private readonly IWpfTextView _view;
+     public ViewTracker(IWpfTextView view)
+     {
+         _view = view;
+         _view.LayoutChanged += OnLayoutChanged;
+         _view.Closed += OnClosed;
+     }
+     private void OnClosed(object? sender, EventArgs e) => Dispose();
+     public void Dispose()
+     {
+         _view.LayoutChanged -= OnLayoutChanged;
+         _view.Closed -= OnClosed;
+     }
+ }
```

### 4. Hardcoded WPF Colors vs Theme-Safe Resources

```diff
- <Border Background="White" BorderBrush="Gray">
-     <TextBlock Foreground="Black" Text="{Binding Title}" />
- </Border>
+ <Border Background="{DynamicResource {x:Static shell:VsBrushes.WindowKey}}"
+         BorderBrush="{DynamicResource {x:Static shell:VsBrushes.ToolWindowBorderKey}}">
+     <TextBlock Foreground="{DynamicResource {x:Static shell:VsBrushes.WindowTextKey}}"
+                Text="{Binding Title}" />
+ </Border>
```

### 5. Eager `NoSolution` Auto-Load vs Narrow `UIContextRules`

```diff
- [ProvideAutoLoad(VSConstants.UICONTEXT.NoSolution_string)]
+ [ProvideAutoLoad(MyContextGuid, PackageAutoLoadFlags.BackgroundLoad)]
+ [ProvideUIContextRule(MyContextGuid, "MyFile", "HasMyFile",
+     new[] { "HasMyFile" }, new[] { "HierSingleSelectionName:\\.mycfg$" })]
```
