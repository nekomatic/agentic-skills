# Tool Windows, Theme-Safe WPF, and MEF Editor Extensibility

Classic in-process extensions expose rich UI via WPF tool windows and hook into
the Visual Studio editor via Managed Extensibility Framework (MEF) exports.
Both surfaces run inside `devenv.exe`, so background loading, theme compliance,
and deterministic cleanup are essential.

## Contents

- [Async Tool Windows (`VSSDK003`)](#async-tool-windows-vssdk003)
- [Toolkit `BaseToolWindow<T>` Pattern](#toolkit-basetoolwindowt-pattern)
- [Theme-Safe WPF (`VsBrushes` and `Themes.UseVsTheme`)](#theme-safe-wpf-vsbrushes-and-themesusevstheme)
- [Editor MEF Exports & Taggers](#editor-mef-exports--taggers)
- [Lifecycle & Disposal Rules](#lifecycle--disposal-rules)

## Async Tool Windows (`VSSDK003`)

Synchronous `ToolWindowPane` constructors run on the UI thread and freeze
Visual Studio when opening docked windows during startup or solution load.
Implement async tool windows instead:

1. Override `GetAsyncToolWindowFactory(Guid toolWindowType)` on your
   `AsyncPackage`, returning `this` for your tool window's GUID.
2. Override `GetToolWindowTitle(Type toolWindowType, int id)`.
3. Override `InitializeToolWindowAsync(Type toolWindowType, int id, CancellationToken ct)`
   to execute I/O, service lookups, and state creation on a **background thread**,
   returning a lightweight state object.
4. Accept that state object in your `ToolWindowPane(MyState state)` constructor
   so WPF construction stays fast and purely in-memory.

For multi-instance windows, register `[ProvideToolWindow(typeof(MyWindow), MultiInstances = true)]`
and pass unique `id` values to `ShowToolWindowAsync`.

## Toolkit `BaseToolWindow<T>` Pattern

`Community.VisualStudio.Toolkit` wraps `IVsAsyncToolWindowFactory` cleanly via
`BaseToolWindow<T>`:

- Implement `GetTitle(int toolWindowId)`, `PaneType => typeof(Pane)`, and
  `Task<FrameworkElement> CreateAsync(int toolWindowId, CancellationToken ct)`.
- Nest a `[Guid("...")] internal sealed class Pane : ToolkitToolWindowPane`
  holding `BitmapImageMoniker = KnownMonikers.StatusInformation` and optional
  `ToolBar = new CommandID(...)`.
- Register `this.RegisterToolWindows();` inside `ToolkitPackage.InitializeAsync`.
- Show windows asynchronously with `await MyWindow.ShowAsync();`.

Remember to null-guard any `Package.GetServiceAsync<TService, TInterface>()`
calls inside `CreateAsync` (`VSSDK006`).

## Theme-Safe WPF (`VsBrushes` and `Themes.UseVsTheme`)

Visual Studio ships Light, Dark, Blue, and High Contrast themes. Hardcoding
`Background="White"` or `Foreground="Black"` breaks contrast and accessibility.

- With CVST, set `toolkit:Themes.UseVsTheme="True"` on the root `UserControl`
  (or bind to a view model property if previewing themes) to apply standard VS
  styles to `Button`, `TextBox`, `ComboBox`, `ListBox`, and `CheckBox`.
- Without CVST (or for custom chrome), bind every brush with `DynamicResource`
  so live theme switching updates immediately without restarting VS:

```xml
<UserControl xmlns:platform="clr-namespace:Microsoft.VisualStudio.Shell;assembly=Microsoft.VisualStudio.Shell.15.0"
             Background="{DynamicResource {x:Static platform:VsBrushes.WindowKey}}"
             Foreground="{DynamicResource {x:Static platform:VsBrushes.WindowTextKey}}">
    <Border BorderBrush="{DynamicResource {x:Static platform:VsBrushes.ToolWindowBorderKey}}"
            BorderThickness="1">
        <TextBlock Text="{Binding StatusMessage}" />
    </Border>
</UserControl>
```

Use `VsColors` for color values inside gradients or brushes and `EnvironmentColors`
when matching tool window tab headers, lists, or borders. Avoid `StaticResource`
for theme brushes; it locks the color at load time.

## Editor MEF Exports & Taggers

Editor extensions are discovered via MEF attributes and must list the assembly
as `<Asset Type="Microsoft.VisualStudio.MefComponent" ... />` inside
`source.extension.vsixmanifest`:

- **View Creation Listener**: Export `IWpfTextViewCreationListener` with
  `[ContentType("text")]` (or `"CSharp"`, `"code"`, etc.) and
  `[TextViewRole(PredefinedTextViewRoles.PrimaryDocument)]`. Never block inside
  its constructor (`VSSDK008`).
- **Tagger Provider**: Export `IViewTaggerProvider` (or `ITaggerProvider`) with
  `[TagType(typeof(TextMarkerTag))]` (or `IClassificationTag` / `ErrorTag`).
  Compute tags lazily against immutable `ITextSnapshot` instances passed to
  `GetTags(NormalizedSnapshotSpanCollection spans)`.
- **Format Definitions**: Export `EditorFormatDefinition` (subclassing
  `MarkerFormatDefinition` or `ClassificationFormatDefinition`) with `[Name(...)]`
  and `[UserVisible(true)]` so users can customize colors under
  Tools -> Options -> Environment -> Fonts and Colors.
- **CVST Shortcut**: Subclass `WpfTextViewCreationListener` or
  `SameWordHighlighterBase` to reduce boilerplate around document events and
  word highlighting.

## Lifecycle & Disposal Rules

- Unsubscribe `IWpfTextView`, `ITextBuffer`, and messenger events in `Closed`
  or `Dispose` (`IDisposable`) so closed documents and editors are garbage
  collected instead of leaking memory inside `devenv.exe`.
- Never store references to `IWpfTextView` or `ITextSnapshot` in static
  collections or long-lived singletons.
- Marshal messenger or background data updates onto the UI thread (or WPF
  `ObservableCollection` updated via `SwitchToMainThreadAsync`) before mutating
  bound view-model properties.
