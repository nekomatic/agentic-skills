# Examples

Curated skeletons demonstrating how the patterns from `references/` wire
together in Windows-native `.NET 8--10` desktop applications. Each folder is a
**subset of source files** for one focused scenario -- not a standalone
buildable solution. Supply your own `.csproj`, package references, and XAML
app bootstrap as described in the paired reference files.

Re-check experimental diagnostic opt-ins (`WPF0001` on `.NET 9`,
`WFO5001`/`WFO5002` on `.NET 9`) and SDK requirements (`Windows App SDK 1.6+`
and `CsWinRT 2.1.1+` for WinUI 3 Native AOT) against your exact target SDK
before copying any snippet.

| Folder | Pairs with reference |
| --- | --- |
| `wpf_fluent_virtualized/` | `references/01_wpf_modern_fluent_and_threading.md` and `references/02_wpf_virtualization_dpi_and_interop.md` |
| `winui3_xbind_dispatcher/` | `references/03_winui3_xbind_dispatcher_and_nav.md` and `references/04_winui3_aot_packaging_and_a11y.md` |
| `winforms_dpi_async/` | `references/05_winforms_modern_dark_async_dpi.md` |

Read each example top-to-bottom alongside its matching reference. The
reference explains *why*; the example shows *how the pieces line up*.

All examples use `Example.*` namespaces, `internal sealed` defaults for
non-XAML/non-CsWinRT types, immutable DTOs, explicit `CancellationToken`
propagation, and zero `null!`/`default!`/`!.` suppressions.
