---
name: dotnet-roslyn-gates
description: >-
  Run deterministic static CI gates on Roslyn analyzer configuration
  (Directory.Build.props, BannedSymbols.txt, VSTHRD, Meziantou, NoWarn suppressions)
  for .NET 8 to .NET 10 solutions. USE FOR: auditing missing TreatWarningsAsErrors,
  BannedApiAnalyzers, deprecated FxCopAnalyzers, or broad NoWarn/pragma
  suppressions. DO NOT USE FOR: analyzer supply-chain prose reviews or writing
  custom analyzers or incremental source generators.
license: MIT
allowed-tools: Read Bash
metadata:
  style: gates
  target-tfm: net8.0-net10.0
---

# Roslyn Analyzer & CI Gates (<= .NET 10)

Validate centralized build-time analyzer coverage and suppression hygiene.
Distilled from cross-source engineering best practices and official documentation.

## Safety Notice

- **Static-only**: Reads `.props`, `.csproj`, and `.cs` as plain text; never
 invokes MSBuild or executes third-party analyzer DLLs.
- Always vet NuGet package provenance and licenses before adding analyzers.

## Invocation

```powershell
uv run scripts/audit_roslyn_config.py <target_dir> --fail-on ERROR
```

## Output Contract

- **stdout**: JSON object (`tool`, `target`, `summary`, `findings[]`).
- **stderr**: Input/usage errors and non-fatal warnings.
- **Exit codes**: `0` clean, `1` blocking findings, `2` usage/missing path.

## Workflow

1. Run `uv run scripts/audit_roslyn_config.py <target_dir>`.
2. Review findings against `references/gate-rules.md`.
3. Adapt `assets/Directory.Build.props` and `assets/BannedSymbols.txt` (verify latest vetted patch versions before committing).
4. Report exact exit code and `file:line` findings.

## Bundled Resources

- Gate rules: [references/gate-rules.md](references/gate-rules.md)
- Scanner script: [scripts/audit_roslyn_config.py](scripts/audit_roslyn_config.py)
- Build props template: [assets/Directory.Build.props](assets/Directory.Build.props)
- Banned symbols template: [assets/BannedSymbols.txt](assets/BannedSymbols.txt)
