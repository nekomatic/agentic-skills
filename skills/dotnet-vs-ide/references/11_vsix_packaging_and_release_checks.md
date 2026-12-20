# VSIX Packaging, Signing, and Release Checks

Shipping a Visual Studio IDE extension requires an accurate manifest, correct
architecture declarations, deterministic signing, and smoke testing in a clean
host before publishing to the Visual Studio Marketplace or an internal gallery.

## `source.extension.vsixmanifest` Essentials

For classic in-proc and hybrid VSIX packages:

- **`<Metadata>`**: Globally unique `<Identity Id="..." Version="..." Publisher="..." />`,
  `Language`, `<DisplayName>`, and `<Description>`.
- **`<Installation>`**: Declare exact tested `InstallationTarget` IDs
  (`Microsoft.VisualStudio.Community`, `Pro`, `Enterprise`) and version bounds
  (e.g., `[17.0, 19.0)`). Include `<ProductArchitecture>amd64</ProductArchitecture>`
  and `<ProductArchitecture>arm64</ProductArchitecture>` only when binaries
  support them (pure MSIL managed assemblies usually run on both; native DLLs
  require explicit matching builds).
- **`<Prerequisites>`**: List minimum VS components such as
  `Microsoft.VisualStudio.Component.CoreEditor` matching your target version
  range.
- **`<Assets>`**:
  - `Microsoft.VisualStudio.VsPackage` pointing to `|%CurrentProject%;PkgdefProjectOutputGroup|`
  - `Microsoft.VisualStudio.MefComponent` pointing to `|%CurrentProject%|` if
    exporting any MEF components
  - Avoid shipping `.pdb` debug symbols or unused test assemblies inside the
    production `.vsix` container (`IncludeDebugSymbolsInVSIXContainer=false`).

Out-of-proc `VisualStudio.Extensibility` projects generate their VSIX metadata
from `ExtensionConfiguration.Metadata` and `.vsextension/` resources during
build rather than requiring a hand-edited `.pkgdef`.

## Signing & Supply Chain Hygiene

- Sign release `.vsix` packages using `VsixSignTool` (or trusted CI hardware /
  cloud signing service such as Azure Trusted Signing) with RFC 3161
  timestamping.
- Never commit `.pfx` certificates or signing passwords to the repository.
- Pin NuGet versions with `Directory.Packages.props` and verify no vulnerable
  transitive packages ship inside the `.vsix` zip payload.
- Keep the previous signed `.vsix` artifact pinned in release storage for
  immediate rollback if users hit a regression.

## Pre-Release Verification Matrix

| Check | Classic In-Proc / Hybrid | Out-of-Proc Extensibility |
| --- | --- | --- |
| TFM Policy | `net472` / `net48` | `net8.0` / `net9.0` / `net10.0` (no post-.NET 10) |
| Static Analyzers | `VSTHRD` + `VSSDK` + `CVST` errors = 0 | `VSTHRD` errors = 0 |
| Install Behavior | Clean install + uninstall + restart | Hot-load install + update without VS restart |
| Sandbox Smoke Test | Load, command, tool window, options, `ActivityLog.xml` clean | Command, remote editor edit, `TraceSource` log clean |
| Theme Verification | Light, Dark, Blue, High Contrast | Light, Dark, Blue, High Contrast (`RemoteUserControl`) |
| Architecture | Verify `amd64` (and `arm64` if declared) | Verify `amd64` (and `arm64` if declared) |
| Manifest Hygiene | No duplicate assets, valid prereqs, signed | Valid `Metadata` ID/version, localized resources, signed |

## Release Steps

1. Run full CI build in `Release` configuration with
   `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`.
2. Inspect the generated `.vsix` zip contents to confirm zero `bin/`/`obj/`
   debris, zero test DLLs, and zero secrets.
3. Install into a fresh Experimental Instance (`devenv.exe /RootSuffix Exp`) or
   clean VM and exercise every command, tool window, options page, and undo
   path.
4. Confirm zero new errors in `ActivityLog.xml` and zero startup-delay Gold
   Bars.
5. Sign the `.vsix`, archive the previous signed artifact for rollback, and
   publish only after explicit release sign-off.
