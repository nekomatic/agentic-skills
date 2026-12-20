# Examples

Curated original MIT skeletons showing how the patterns from `references/` wire
together in `.NET 8--10` cross-platform desktop applications. Each folder is a
**subset of source files** focused on one architecture slice -- not a standalone
compiled solution. Generated XAML/source-generator outputs, app icons, and
installer manifests are intentionally omitted.

Confirm target TFMs (`net8.0`, `net9.0`, or `net10.0`), OS support (Linux is
supported by Avalonia and Uno Skia Desktop, not by `.NET MAUI`), and package
versions before adapting any snippet into a buildable project.

| Folder | Pairs with reference | Key patterns demonstrated |
| --- | --- | --- |
| `avalonia_compiled_mvvm/` | `references/01_avalonia_ui_and_aot.md` and `references/04_mvvm_reactive_and_dynamicdata.md` | Compiled `x:DataType` bindings, `CommunityToolkit.Mvvm` `partial` `[ObservableProperty]` + `[RelayCommand]`, `WeakReferenceMessenger`, `DynamicData` `SourceCache`, synchronous DI with `ShutdownRequested` cleanup, `.csproj` AOT hygiene |
| `uno_mvux_feed/` | `references/02_uno_platform_and_mvux.md` | Skia desktop (`net10.0-desktop`) host & explicit DI, typed `ViewMap`/`RouteMap` navigation, immutable MVUX `IState<T>` / `IFeed<T>` + `UpdateMessageAsync`, `JsonSerializerContext`, cancellation-safe HTTPS client |
| `maui_hybrid_bridge/` | `references/03_maui_and_blazor_hybrid.md` | `#if DEBUG` DevTools gating, single HTTPS `AddHttpClient`, platform-scoped `#if WINDOWS`/`MACCATALYST` DI, hardened `[JSInvokable]` interop with path/size guards + `ISecureStorage`, per-window `HWND` + `SafeIconHandle` (`DestroyIcon`) |

Read each example top-to-bottom alongside its paired reference. The reference
explains *why*; the example shows *how the pieces connect*.

Namespaces use `CrossPlatformDesktop.<Feature>` as placeholders. Adjust them
to your own organization prefix when copying.
