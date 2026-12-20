# .NET Systems Interop, Concurrency & BCL Gate Rules (<= .NET 10)

Distilled from cross-source engineering best practices and official documentation.

| Rule ID | Severity | Condition Detected | Why It Matters | Remediation |
| --- | --- | --- | --- | --- |
| `SYS001` | `WARN` | `[DllImport]` attribute without `[LibraryImport]` migration | Runtime marshaling breaks Native AOT and adds stub overhead | Migrate to source-generated `[LibraryImport]` + `DisableRuntimeMarshalling` |
| `SYS002` | `ERROR` | `[DllImport]` or `[LibraryImport]` missing `[DefaultDllImportSearchPaths]` | Permits DLL planting/hijacking via current working directory | Apply `[DefaultDllImportSearchPaths(DllImportSearchPath.System32)]` or safe directory |
| `SYS003` | `ERROR` | Unbounded `new string(sbyte*)` / `Marshal.PtrToStringAnsi` | Reads past un-terminated native buffers (over-read crash / info leak) | Use bounded `Utf8StringMarshaller` or `MemoryMarshal.CreateReadOnlySpanFromNullTerminated` with cap |
| `SYS004` | `WARN` | `new TaskCompletionSource` without `RunContinuationsAsynchronously` | Continuations can hijack completing thread and deadlock locks | Pass `TaskCreationOptions.RunContinuationsAsynchronously` |
| `SYS005` | `ERROR` | `Random.Shared` near token/secret/nonce/key identifiers | Non-cryptographic PRNG makes tokens/nonces predictable | Use `System.Security.Cryptography.RandomNumberGenerator` |
| `SYS006` | `WARN` | `.ToLower` / `.ToUpper` without `CultureInfo` or `Ordinal` | Locale-dependent Turkish-I bugs break identifiers and auth checks | Use `ToLowerInvariant`/`ToUpperInvariant` or `StringComparison.Ordinal` |
| `SYS007` | `WARN` | Null-forgiving operator (`null!`, `!.`) | Suppresses nullable flow analysis and hides runtime NREs | Use `required init`, `Option<T>`, `Try*(out var...)`, or explicit guards |
| `SYS008` | `WARN` | Unsealed class implementing `IDisposable` lacking `Dispose(` method or `protected virtual void Dispose(bool)` | Leaks native handles or violates inheritance disposal contract | Seal the class and implement `Dispose`, or implement full virtual `Dispose(bool)` |

## False-Positive Notes

- `SYS001` / `SYS002`: skip only when targeting legacy non-Windows platforms where `DllImportSearchPath.System32` does not apply (use `SafeDirectories` / `AssemblyDirectory`).
- `SYS005`: heuristic checks a 160-character window around `Random.Shared` for `token|secret|nonce|password|apikey|key`.
