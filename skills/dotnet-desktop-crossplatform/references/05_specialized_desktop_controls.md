# Specialized Desktop Controls: AvalonEdit & AvalonDock MVVM

## Contents

- [1. `AvalonEdit` Visual Architecture Overview](#1-avalonedit-visual-architecture-overview)
- [2. Custom Gutter Margins (`AbstractMargin`)](#2-custom-gutter-margins-abstractmargin)
- [3. Active Line Highlights (`IBackgroundRenderer`) and `.xshd` Highlighting](#3-active-line-highlights-ibackgroundrenderer-and-xshd-highlighting)
- [4. `AvalonEdit` Zero-Allocation and Disposal Rules](#4-avalonedit-zero-allocation-and-disposal-rules)
- [5. `AvalonDock` v5 Harness Choice and Deterministic 6-Zone Split](#5-avalondock-v5-harness-choice-and-deterministic-6-zone-split)
- [6. `AvalonDock` MVVM ViewModels and Theme Synchronization](#6-avalondock-mvvm-viewmodels-and-theme-synchronization)
- [7. Layout Serialization, `ContentId` Stability, and Checklist](#7-layout-serialization-contentid-stability-and-checklist)

## 1. `AvalonEdit` Visual Architecture Overview

`ICSharpCode.AvalonEdit` (MIT) separates text rendering into focused extension
points. Use these primitives for source viewers, log consoles, and disassembly
debuggers:

| Component | Base / Interface | Layer | Typical Role |
| --- | --- | --- | --- |
| **Gutter Margin** | `AbstractMargin` | Left margin bar | Interactive breakpoint, bookmark, fold, or line-number strips |
| **Background Renderer** | `IBackgroundRenderer` | `KnownLayer.Background` | Full-width highlight bands (active instruction pointer, diffs) |
| **Line Transformer** | `DocumentColorizingTransformer` | Text formatting | Per-line dynamic token colorization |
| **Syntax Highlighting** | `IHighlightingDefinition` | Tokenization | `.xshd` XML rules for keywords, registers, literals, comments |

> **Platform note**: Original `ICSharpCode.AvalonEdit` targets WPF; for
> cross-platform Avalonia apps, use the community port `AvaloniaEdit` which
> mirrors the same `AbstractMargin`, `IBackgroundRenderer`, and `TextView`
> architecture (verify exact package version against `net8.0`--`net10.0`).

## 2. Custom Gutter Margins (`AbstractMargin`)

When deriving from `AbstractMargin`, always detach events from `oldTextView`
before subscribing to `newTextView`, draw a transparent background for full
strip hit-testing, iterate **only** `tv.VisualLines`, and subtract
`tv.VerticalOffset` when converting document coordinates to viewport pixels:

```csharp
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using ICSharpCode.AvalonEdit.Editing;
using ICSharpCode.AvalonEdit.Rendering;

internal enum BreakpointState { None, Enabled, Disabled }

internal sealed class BreakpointMargin : AbstractMargin
{
    private static readonly Brush EnabledBrush = CreateFrozenBrush(0xE6, 0x39, 0x46);
    private static readonly Pen EnabledPen = CreateFrozenPen(EnabledBrush, 1.5);
    private static readonly Pen DisabledPen =
        CreateFrozenPen(CreateFrozenBrush(0xFF, 0x75, 0x8F), 1.5);

    private readonly Func<int, BreakpointState> _getState;
    private readonly Action<int> _toggle;

    internal BreakpointMargin(Func<int, BreakpointState> getState, Action<int> toggle)
    {
        _getState = getState;
        _toggle = toggle;
        Width = 18;
    }

    private static SolidColorBrush CreateFrozenBrush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    private static Pen CreateFrozenPen(Brush brush, double thickness)
    {
        var pen = new Pen(brush, thickness);
        pen.Freeze();
        return pen;
    }

    protected override void OnTextViewChanged(TextView oldTextView, TextView newTextView)
    {
        if (oldTextView is not null)
        {
            oldTextView.VisualLinesChanged -= OnViewInvalidated;
            oldTextView.ScrollOffsetChanged -= OnViewInvalidated;
        }

        base.OnTextViewChanged(oldTextView, newTextView);

        if (newTextView is not null)
        {
            newTextView.VisualLinesChanged += OnViewInvalidated;
            newTextView.ScrollOffsetChanged += OnViewInvalidated;
        }

        InvalidateVisual();
    }

    private void OnViewInvalidated(object? sender, EventArgs e) => InvalidateVisual();

    protected override HitTestResult HitTestCore(PointHitTestParameters hitTestParameters) =>
        new PointHitTestResult(this, hitTestParameters.HitPoint);

    protected override void OnRender(DrawingContext dc)
    {
        var tv = TextView;
        if (tv is null || !tv.VisualLinesValid)
        {
            return;
        }

        dc.DrawRectangle(
            Brushes.Transparent,
            null,
            new Rect(0, 0, RenderSize.Width, RenderSize.Height));

        double centerX = RenderSize.Width / 2.0;
        const double radius = 5.5;

        foreach (var vl in tv.VisualLines)
        {
            int lineNumber = vl.FirstDocumentLine.LineNumber;
            var state = _getState(lineNumber);
            if (state == BreakpointState.None)
            {
                continue;
            }

            double top = vl.GetTextLineVisualYPosition(vl.TextLines[0], VisualYPosition.LineTop)
                - tv.VerticalOffset;
            double bottom = vl.GetTextLineVisualYPosition(vl.TextLines[^1], VisualYPosition.LineBottom)
                - tv.VerticalOffset;
            double centerY = top + (bottom - top) / 2.0;

            if (state == BreakpointState.Enabled)
            {
                dc.DrawEllipse(EnabledBrush, EnabledPen, new Point(centerX, centerY), radius, radius);
            }
            else if (state == BreakpointState.Disabled)
            {
                dc.DrawEllipse(null, DisabledPen, new Point(centerX, centerY), radius, radius);
            }
        }
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        var tv = TextView;
        if (tv is null)
        {
            return;
        }

        var pos = e.GetPosition(tv);
        var vl = tv.GetVisualLineFromVisualTop(pos.Y + tv.VerticalOffset);
        if (vl is not null)
        {
            _toggle(vl.FirstDocumentLine.LineNumber);
            InvalidateVisual();
            e.Handled = true;
        }

        base.OnMouseLeftButtonDown(e);
    }
}
```

When removing a margin dynamically or closing its host window, remove it from
`TextArea.LeftMargins` (which triggers `OnTextViewChanged(oldTextView, null)`)
so `VisualLinesChanged` and `ScrollOffsetChanged` unsubscribe cleanly.

## 3. Active Line Highlights (`IBackgroundRenderer`) and `.xshd` Highlighting

Highlight an active execution line without mutating document text or syntax
spans by registering an `IBackgroundRenderer` on `KnownLayer.Background`:

```csharp
using System.Windows;
using System.Windows.Media;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Rendering;

internal sealed class ActiveLineRenderer : IBackgroundRenderer
{
    private static readonly Brush HighlightBrush = CreateBrush();
    private static readonly Pen HighlightPen = CreatePen();

    private readonly TextEditor _editor;
    private int _activeLine = -1;

    internal ActiveLineRenderer(TextEditor editor) => _editor = editor;

    public KnownLayer Layer => KnownLayer.Background;

    private static Brush CreateBrush()
    {
        var brush = new SolidColorBrush(Color.FromArgb(0x40, 0xFF, 0xB7, 0x03));
        brush.Freeze();
        return brush;
    }

    private static Pen CreatePen()
    {
        var penBrush = new SolidColorBrush(Color.FromRgb(0xFF, 0xB7, 0x03));
        penBrush.Freeze();
        var pen = new Pen(penBrush, 1.0);
        pen.Freeze();
        return pen;
    }

    internal void SetActiveLine(int lineNumber)
    {
        _activeLine = lineNumber;
        _editor.TextArea.TextView.InvalidateLayer(KnownLayer.Background);
        if (_editor.Document is not null && lineNumber > 0 && lineNumber <= _editor.Document.LineCount)
        {
            _editor.ScrollTo(lineNumber, 1);
        }
    }

    public void Draw(TextView textView, DrawingContext dc)
    {
        if (_activeLine <= 0 || !textView.VisualLinesValid || _editor.Document is null)
        {
            return;
        }

        if (_activeLine > _editor.Document.LineCount)
        {
            return;
        }

        var docLine = _editor.Document.GetLineByNumber(_activeLine);
        var segment = new TextSegment { StartOffset = docLine.Offset, Length = docLine.Length };
        foreach (var rect in BackgroundGeometryBuilder.GetRectsForSegment(textView, segment))
        {
            var fullWidthRect = new Rect(0, rect.Y, textView.ActualWidth, rect.Height);
            dc.DrawRectangle(HighlightBrush, HighlightPen, fullWidthRect);
        }
    }
}
```

### Safe `.xshd` Loading and Search Panel

Load custom `.xshd` syntax rules from embedded assembly resources using a
hardened `XmlReader` (with `DtdProcessing.Prohibit` and `XmlResolver = null` to
block XXE):

```csharp
using System.Xml;
using ICSharpCode.AvalonEdit.Highlighting;
using ICSharpCode.AvalonEdit.Highlighting.Xshd;

internal static class SyntaxLoader
{
    internal static IHighlightingDefinition? LoadEmbedded(Type anchor, string resourceName)
    {
        using var stream = anchor.Assembly.GetManifestResourceStream(resourceName);
        if (stream is null)
        {
            return null;
        }

        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null
        };
        using var reader = XmlReader.Create(stream, settings);
        return HighlightingLoader.Load(reader, HighlightingManager.Instance);
    }
}
```

Install built-in `Ctrl+F` search via `SearchPanel.Install(editor.TextArea)`,
insert custom margins into `editor.TextArea.LeftMargins`, and add background
renderers to `editor.TextArea.TextView.BackgroundRenderers` once on view load
(prevent duplicate insertion across tab switches).

## 4. `AvalonEdit` Zero-Allocation and Disposal Rules

- **Freeze every `Brush` and `Pen`**: Unfrozen brushes allocated inside
  `OnRender` / `Draw` trigger severe GC spikes during scrolling.
- **Iterate only `TextView.VisualLines`**: Never enumerate `Document.Lines`
  during render passes; a 50,000-line file will freeze the UI thread.
- **Always subtract `tv.VerticalOffset`**: Visual line Y positions live in
  document space, not viewport coordinates.
- **Transparent hit-testing rectangle**: Without a full-strip
  `Brushes.Transparent` background fill, clicks between gutter icons fall
  through.
- **Detach symmetrically**: Remove custom margins and renderers on unload so
  the editor does not retain ViewModel delegates past window closure.

## 5. `AvalonDock` v5 Harness Choice and Deterministic 6-Zone Split

`Dirkster.AvalonDock` v5 supports IDE-style dockable workspaces with two
principal modes:

1. **Explicit `<LayoutRoot>` Hierarchy (recommended for deterministic splits)**:
   Locks proportional split ratios (`DockHeight="1.6*"`, `DockWidth="1.15*"`)
   and orientations deterministically on first launch prior to layout
   rehydration.
2. **`ToggleDockingManager` (`DockZone`-driven)**: Suited to plugin-style IDEs
   that dock panels dynamically to zones (`LeftTop`, `LeftBottom`, `RightTop`,
   `RightBottom`, `BottomLeft`, `BottomRight`). Unregistered dynamic tools
   default to auto-hide `LayoutAnchorSide` bars unless an explicit
   `<LayoutRoot>` or zone-orientation helper configures them. Use
   `LayoutPriority="BottomFullWidth"` when bottom panes must span the entire
   window width beneath side docks.

> **Layout update strategies**: For custom docking rules (for example, forcing
> newly opened documents into a dedicated pane or blocking auto-hide for pinned
> tools), implement `ILayoutUpdateStrategy` (`BeforeInsertAnchorable` /
> `BeforeInsertDocument`) rather than mutating visual trees manually.

Minimal 6-zone `<LayoutRoot>` skeleton:

```xml
<avalonDock:DockingManager x:Name="DockingManager"
                           Theme="{Binding CurrentDockTheme}"
                           DocumentsSource="{Binding OpenDocuments}"
                           ActiveContent="{Binding ActiveDocument, Mode=TwoWay}">
  <avalonDock:DockingManager.LayoutItemContainerStyleSelector>
    <local:PanesStyleSelector>
      <local:PanesStyleSelector.ToolStyle>
        <Style TargetType="{x:Type avalonDock:LayoutAnchorableItem}">
          <Setter Property="Title" Value="{Binding Model.Title}" />
          <Setter Property="ContentId" Value="{Binding Model.ContentId}" />
          <Setter Property="CanClose" Value="{Binding Model.CanClose, FallbackValue=False}" />
          <Setter Property="CanHide" Value="{Binding Model.CanHide, FallbackValue=True}" />
          <Setter Property="CanFloat" Value="True" />
          <Setter Property="Visibility" Value="{Binding Model.IsVisible, Converter={StaticResource BoolToVisConverter}, Mode=TwoWay}" />
        </Style>
      </local:PanesStyleSelector.ToolStyle>
      <local:PanesStyleSelector.DocumentStyle>
        <Style TargetType="{x:Type avalonDock:LayoutDocumentItem}">
          <Setter Property="Title" Value="{Binding Model.Title}" />
          <Setter Property="ContentId" Value="{Binding Model.ContentId}" />
          <Setter Property="ToolTip" Value="{Binding Model.ToolTip}" />
          <Setter Property="IsActive" Value="{Binding Model.IsActive, Mode=TwoWay}" />
        </Style>
      </local:PanesStyleSelector.DocumentStyle>
    </local:PanesStyleSelector>
  </avalonDock:DockingManager.LayoutItemContainerStyleSelector>

  <avalonDock:LayoutRoot>
    <avalonDock:LayoutPanel Orientation="Vertical">
      <avalonDock:LayoutPanel Orientation="Horizontal">
        <avalonDock:LayoutAnchorablePaneGroup Orientation="Vertical" DockWidth="360">
          <avalonDock:LayoutAnchorablePane DockHeight="1.6*">
            <avalonDock:LayoutAnchorable Title="EXPLORER" ContentId="Tool_LeftTop" CanClose="False" />
          </avalonDock:LayoutAnchorablePane>
          <avalonDock:LayoutAnchorablePane DockHeight="*">
            <avalonDock:LayoutAnchorable Title="OUTLINE" ContentId="Tool_LeftBottom" CanClose="False" />
          </avalonDock:LayoutAnchorablePane>
        </avalonDock:LayoutAnchorablePaneGroup>

        <avalonDock:LayoutDocumentPaneGroup>
          <avalonDock:LayoutDocumentPane />
        </avalonDock:LayoutDocumentPaneGroup>

        <avalonDock:LayoutAnchorablePaneGroup Orientation="Vertical" DockWidth="400">
          <avalonDock:LayoutAnchorablePane DockHeight="*">
            <avalonDock:LayoutAnchorable Title="MONITOR" ContentId="Tool_RightTop" CanClose="False" />
          </avalonDock:LayoutAnchorablePane>
          <avalonDock:LayoutAnchorablePane DockHeight="1.4*">
            <avalonDock:LayoutAnchorable Title="PROPERTIES" ContentId="Tool_RightBottom" CanClose="False" />
          </avalonDock:LayoutAnchorablePane>
        </avalonDock:LayoutAnchorablePaneGroup>
      </avalonDock:LayoutPanel>

      <avalonDock:LayoutAnchorablePaneGroup Orientation="Horizontal" DockHeight="240">
        <avalonDock:LayoutAnchorablePane DockWidth="1.15*">
          <avalonDock:LayoutAnchorable Title="LOGS" ContentId="Tool_BottomLeft" CanClose="False" />
        </avalonDock:LayoutAnchorablePane>
        <avalonDock:LayoutAnchorablePane DockWidth="*">
          <avalonDock:LayoutAnchorable Title="DEBUGGER" ContentId="Tool_BottomRight" CanClose="False" />
        </avalonDock:LayoutAnchorablePane>
      </avalonDock:LayoutAnchorablePaneGroup>
    </avalonDock:LayoutPanel>
  </avalonDock:LayoutRoot>
</avalonDock:DockingManager>
```

## 6. `AvalonDock` MVVM ViewModels and Theme Synchronization

Base every dockable pane on a shared `ObservableObject` hierarchy using
`CommunityToolkit.Mvvm` `partial` properties (`.NET 9/10`):

```csharp
using CommunityToolkit.Mvvm.ComponentModel;

internal abstract partial class PaneViewModel : ObservableObject
{
    [ObservableProperty]
    public partial string Title { get; set; } = string.Empty;

    public abstract string ContentId { get; }

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    [ObservableProperty]
    public partial bool IsActive { get; set; }
}

internal abstract partial class ToolViewModel : PaneViewModel
{
    [ObservableProperty]
    public partial bool IsVisible { get; set; } = true;

    public virtual bool CanClose => false;
    public virtual bool CanHide => true;
}

internal abstract partial class DocumentViewModel : PaneViewModel
{
    [ObservableProperty]
    public partial string? FilePath { get; set; }

    [ObservableProperty]
    public partial string ToolTip { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsDirty { get; set; }
}
```

When switching Light/Dark themes, swap **both** the application
`ResourceDictionary` entries and `DockingManager.Theme` (e.g.,
`ArcDarkTheme` / `ArcLightTheme`) so floating windows, auto-hide tabs, and
splitters stay visually synchronized.

## 7. Layout Serialization, `ContentId` Stability, and Checklist

1. **Assign permanent `ContentId` keys**: Use stable logical identifiers such
   as `Tool_PropertyInspector` -- never random GUIDs or runtime hashes.
2. **Cancel orphaned panes safely**: During `XmlLayoutSerializer` rehydration,
   match `anchorable.ContentId` against DI-registered tools and set
   `args.Cancel = true` for removed/deprecated panes so blank tabs never appear.
   Detach the `LayoutSerializationCallback` handler after deserializing.
3. **Hide instead of closing heavy tool panes**: Set `CanClose="False"` and
   toggle `IsVisible` so users do not destroy and rebuild heavy editor/log views.
4. **Sanitize persisted XML**: Store layout files inside per-user app data,
   cap file size before reading, and avoid trusting arbitrary untrusted layout
   XML from external sources.

```csharp
using AvalonDock;
using AvalonDock.Layout;
using AvalonDock.Layout.Serialization;

internal static class DockLayoutLoader
{
    internal static void Restore(
        DockingManager manager,
        string layoutXmlPath,
        IReadOnlyDictionary<string, ToolViewModel> toolsById)
    {
        var serializer = new XmlLayoutSerializer(manager);
        void OnCallback(object? sender, LayoutSerializationCallbackEventArgs args)
        {
            if (args.Model is not LayoutAnchorable anchorable)
            {
                return;
            }

            if (toolsById.TryGetValue(anchorable.ContentId, out var tool))
            {
                args.Content = tool;
            }
            else
            {
                args.Cancel = true;
            }
        }

        serializer.LayoutSerializationCallback += OnCallback;
        try
        {
            serializer.Deserialize(layoutXmlPath);
        }
        finally
        {
            serializer.LayoutSerializationCallback -= OnCallback;
        }
    }
}
```
