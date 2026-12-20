# 08. Supply-Chain Security & Build-Time Hygiene

Unlike normal runtime libraries, Roslyn analyzers, source generators, IL
weavers, and build-time CLI codegen tools **execute arbitrary code inside the
compiler process during `dotnet build` and IDE design-time builds**. Treat
every analyzer/generator dependency with the same rigor as a CI execution step.

## Threat Model

| Surface | Risk | Concrete Mitigation |
| --- | --- | --- |
| Third-party analyzer/generator NuGet package | Arbitrary code execution during restore/build/IDE load; exfiltration of secrets | NuGet package source mapping, CPM, committed lockfiles, source audit |
| Unprivileged fork PRs running `dotnet build` | Untrusted PR alters generator/MSBuild targets to steal CI tokens or signing keys | Split PR validation (no secrets) from signed release builds |
| CLI codegen DLL-reflection mode (`NSwag` assembly mode) | Loads and runs the compiled app assembly during build | Feed static committed OpenAPI JSON/YAML specs (`fromDocument`) in isolated CI |
| Global `<NoWarn>` / broad `#pragma` | Masks weak crypto (`CA5350`), SQLi (`CA2100`), AOT crashes (`IL2026`/`IL3050`), deadlocks (`VSTHRD`) | Promote critical diagnostics to `error`; forbid blanket `<NoWarn>` |
| Non-permissive / unvetted licenses | Legal exposure (e.g., copyleft/commercial licenses bundled unexpectedly) | Verify license before adding; prefer MIT / Apache-2.0 |
| Compromised transitive analyzer dependency | Malicious code injected via transitive update | `PrivateAssets="all"`, pinned versions, lockfiles, Dependabot/Renovate review |

## Hardening Controls (`nuget.config` & `Directory.Packages.props`)

1. **Package source mapping**: Bind internal package prefixes strictly to your
   private feed and public packages to `nuget.org` so dependency-confusion
   attacks cannot hijack analyzer names.

```xml
<configuration>
  <packageSourceMapping>
    <packageSource key="nuget.org">
      <package pattern="*" />
    </packageSource>
    <packageSource key="internal-feed">
      <package pattern="MyCompany.*" />
    </packageSource>
  </packageSourceMapping>
</configuration>
```

2. **Central Package Management + Lockfiles**: Pin exact patch versions in
   `Directory.Packages.props` and enable `<RestorePackagesWithLockFile>true</RestorePackagesWithLockFile>`
   so CI restores with `--locked-mode`.
3. **Zero-secret fork-PR builds**: Never pass signing keys, NuGet push tokens,
   or cloud deployment credentials into CI jobs that build untrusted pull
   request branches or run third-party codegen.
4. **Separate read-only spec generation from app builds**: Run OpenAPI client
   generation from checked-in specs in a locked container or verify drift in CI
   via `git diff --exit-code`.

## License Hygiene Checklist

- Prefer **MIT** and **Apache-2.0** analyzer and generator packages
  (`BannedApiAnalyzers`, `PublicApiAnalyzers`, `Meziantou.Analyzer`,
  `Microsoft.VisualStudio.Threading.Analyzers`, `Roslynator`, `ComputeSharp`,
  `CodeConverter`, `NSwag`).
- Preserve required notices when using **UIUC/NCSA** (`ILGPU`) or
  **BSD-3-Clause** dependencies.
- Flag `LGPL`, `GPL`, `AGPL`, `SSAL`, or commercial tools (such as `NDepend`)
  for explicit legal/procurement approval before adoption.
- Remove deprecated `Microsoft.CodeAnalysis.FxCopAnalyzers` and archived
  `dotnet/roslyn-analyzers` references.

## Supply-Chain Audit Checklist

- [ ] NuGet package source mapping restricts every analyzer/generator prefix.
- [ ] All analyzer/generator versions are pinned in CPM with committed
  `packages.lock.json` and CI `--locked-mode`.
- [ ] Every analyzer/generator/weaver license is documented and approved.
- [ ] Fork-PR CI jobs execute with zero signing keys or publish tokens.
- [ ] OpenAPI/codegen pipelines read static committed spec files only (no
  untrusted assembly reflection).
- [ ] Zero blanket `<NoWarn>` entries hide `IL2026`, `IL3050`, `VSTHRD*`, or
  `CA5xxx`.
- [ ] Custom analyzer/generator projects pass `RS1035` (no I/O or network) and
  `RS1036` (`EnforceExtendedAnalyzerRules=true`).
