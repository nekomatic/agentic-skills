# Baseline: Visual Studio Extensibility Models, Versions, and TFMs

This reference defines the hosting topology, target Visual Studio versions,
target framework monikers (TFMs), and core NuGet/analyzer dependencies for
Visual Studio IDE (Community, Pro, Enterprise on Windows) extensions written in
C#.

## Supported Visual Studio Versions & Architectures

- **Visual Studio 2022 (`17.x`)**: First 64-bit Visual Studio (`amd64` and
  `arm64`). Extensions targeting VS 2022+ declare `<ProductArchitecture>amd64</ProductArchitecture>`
  (and/or `arm64`) inside `source.extension.vsixmanifest`.
- **Visual Studio 2026 (`18.x`)**: Continues 64-bit architecture and modernizes
  the out-of-process `VisualStudio.Extensibility` SDK build tooling (note that
  newer SDK templates may use Visual Studio build-target monikers alongside
  `.NET 8`/`9`/`10` runtimes). Keep library/out-of-proc `.NET` TFMs capped at
  `net8.0`, `net9.0`, or `net10.0`.
- **Minimum Version Strategy**: Declare the narrowest `InstallationTarget`
  range you actually test, for example `Version="[17.0, 19.0)"` only after
  verifying both major versions. Do not raise the minimum supported VS version
  implicitly when adopting a newer analyzer pack.

## Three Hosting Topologies

| Dimension | Out-of-Proc `VisualStudio.Extensibility` | Hybrid In-Proc Bridge | Classic In-Proc `VSSDK` / `CVST` |
| --- | --- | --- | --- |
| Target TFM | `net8.0` / `net9.0` / `net10.0` | `net472` / `net48` (+ broker) | `net472` / `net48` |
| Execution Process | Isolated worker process | `devenv.exe` + worker | Inside `devenv.exe` |
| Crash & Hang Isolation | Full; crash cannot kill VS | Partial; shim shares fate | None; unhandled crash kills VS |
| UI-Thread Blocking Risk | Eliminated across JSON-RPC | Possible inside shim | High without `JTF` discipline |
| Hot Install / Update | Supported without VS restart | Requires VS restart | Requires VS restart |
| UI Surface | `RemoteUserControl` (XAML binding) | Remote + classic WPF | Full WPF / Win32 / MEF |
| Legacy `IVs*` / `EnvDTE` / MEF | Limited to brokered/remote APIs | Full via thin shim | Full native access |

## Decision Rule

1. **Default to Out-of-Proc (`VisualStudio.Extensibility`)** for greenfield
   commands, document linters, output-window writers, simple dialogs, and
   `RemoteUserControl` tool windows that do not need raw MEF/COM.
2. **Use Hybrid (`RequiresInProcessHosting = true`)** when modernizing an
   existing extension or when 90% of logic fits out-of-proc and only a small
   feature requires legacy `IVs*`, `EnvDTE`, or MEF editor adornments.
3. **Use Classic In-Proc (`VSSDK` + `Community.VisualStudio.Toolkit`)** when
   deep Solution Explorer filtering, complex WPF tool windows, custom language
   services/MEF taggers, or extensive `AsyncPackage` COM integration dominate.

## Core NuGet & Analyzer Baseline

### Classic In-Proc & Hybrid (`net472` / `net48`)

- `Microsoft.VisualStudio.SDK` (version matching minimum VS major version)
- `Community.VisualStudio.Toolkit.17` (or matching major toolkit package)
- `Community.VisualStudio.Toolkit.Analyzers` (`CVST001`--`CVST010`)
- `Microsoft.VisualStudio.Threading.Analyzers` (`VSTHRD001`--`200`)
- `Microsoft.VisualStudio.SDK.Analyzers` (`VSSDK001`--`010`, `VSSDK012`)

### Out-of-Proc (`net8.0` / `net9.0` / `net10.0`)

- `Microsoft.VisualStudio.Extensibility.Sdk` and
  `Microsoft.VisualStudio.Extensibility.Build` (or unified VS SDK build SDK)
- `Microsoft.VisualStudio.Threading.Analyzers` (`VSTHRD001`--`200`) -- still
  recommended out-of-proc to catch `.Result`/`.Wait()`, `async void`, and
  unobserved tasks.

## Hard Scope Boundaries

- **Zero VS Code**: This baseline covers Visual Studio IDE on Windows only.
- **Zero post-.NET 10 previews**: Keep every `.NET` TFM at `net8.0`, `net9.0`,
  or `net10.0`; classic in-proc remains on `net472` or `net48`.
- **No `packages.config` for new projects**: Prefer SDK-style or
  `<PackageReference>` with Central Package Management (`Directory.Packages.props`).
