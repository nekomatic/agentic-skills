# Examples

Original MIT-licensed `.NET 8--10` integration skeletons demonstrating how the
patterns from `references/` wire together. These folders are focused source
subsets (not buildable solutions) and contain zero binaries or build outputs.

| Folder | Pairs With Reference | Key Patterns |
| --- | --- | --- |
| `libraryimport_safehandle/` | `01`, `02`, `09` | `[LibraryImport]`, `[DefaultDllImportSearchPaths(System32)]`, `[assembly: DisableRuntimeMarshalling]`, `SafeHandleZeroOrMinusOneIsInvalid`, `Marshal.GetLastPInvokeError` |
| `unmanaged_callers_only_aot/` | `05`, `08`, `07` | `[UnmanagedCallersOnly]`, `try/catch` boundary, `Interlocked` ID counter, bounded `(byte* ptr, int length)` span, `GCHandle` single-owner cleanup |
| `comwrappers_native_abi/` | `04`, `09`, `11` | `[GeneratedComInterface]`, `[GeneratedComClass]`, `HRESULT` return codes, release-on-error `QueryInterface` |

All examples use `internal sealed` defaults (reserving `public` strictly for
exported C-ABI entry points), explicit `CancellationToken` signatures where
async, zero `null!`/`default!`/`!.` suppressions, and target `net8.0;net9.0;net10.0`.
