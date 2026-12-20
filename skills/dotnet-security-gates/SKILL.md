---
name: dotnet-security-gates
description: >-
  Run deterministic static security gates on .NET 8 to .NET 10 projects using a
  bundled Python script and BannedSymbols.Security.txt. USE FOR: scanning for
  hardcoded ClientSecret literals, disabled TLS validation, BinaryFormatter,
  FromSqlRaw interpolation, weak hashes, ValidateAudience false, or CORS wildcards.
  DO NOT USE FOR: manual OWASP prose audits
  or implementing auth flows.
license: MIT
allowed-tools: Read Bash
metadata:
  style: gates
  target-tfm: net8.0-net10.0
---

# .NET Security Static Gates (<= .NET 10)

Scan `.NET` source and config files for high-confidence security regressions.
Distilled from cross-source engineering best practices and official documentation.

## Safety Notice

- **Static-only**: Reads `.cs` and `.json` files as plain text; never builds or
 runs target code or installs external packages.
- Never print discovered secrets verbatim in PR comments or logs; report only
 rule ID, `file:line`, and remediation.

## Invocation

```powershell
uv run scripts/audit_security.py <target_dir> --fail-on ERROR
```

## Output Contract

- **stdout**: JSON object (`tool`, `target`, `summary`, `findings[]`).
- **stderr**: Input/usage errors and non-fatal read warnings.
- **Exit codes**: `0` clean, `1` blocking findings, `2` usage/missing path.

## Workflow

1. Run `uv run scripts/audit_security.py <target_dir>`.
2. Map each finding using `references/gate-rules.md`.
3. Add `assets/BannedSymbols.Security.txt` via `Microsoft.CodeAnalysis.BannedApiAnalyzers`
 to block banned APIs at compile time.
4. Confirm zero hardcoded credentials, zero TLS bypasses, and exact CORS origins.

## Bundled Resources

- Gate rules: [references/gate-rules.md](references/gate-rules.md)
- Scanner script: [scripts/audit_security.py](scripts/audit_security.py)
- Banned APIs list: [assets/BannedSymbols.Security.txt](assets/BannedSymbols.Security.txt)
