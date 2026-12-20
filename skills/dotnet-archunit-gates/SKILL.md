---
name: dotnet-archunit-gates
description: >-
  Run deterministic static architecture and DI-boundary gates on .NET 8 to .NET 10
  solutions using a bundled Python script and TNG ArchUnitNET test template. USE
  FOR: detecting Domain-to-Infrastructure dependency leaks, Scrutor.Scan or
  DispatchProxy AOT hazards, and singleton Stateless StateMachine bugs. DO NOT USE
  FOR: prose architecture reviews (use architecture read only review checks) or
  choosing between VSA and Clean Architecture.
license: MIT
allowed-tools: Read Bash
metadata:
  style: gates
  target-tfm: net8.0-net10.0
---

# Architecture & ArchUnitNET Static Gates (<= .NET 10)

Enforce Clean Architecture / SOLID boundaries and AOT-safe DI statically.
Distilled from cross-source engineering best practices and official documentation.

## Safety Notice

- **Static-only**: Reads `.cs` and `.csproj` files as plain text; never builds target code.
- Adapt `assets/ArchitectureTests.cs` manually in the target test project for compiled IL verification.

## Invocation

```powershell
uv run scripts/audit_architecture.py <target_dir> --fail-on ERROR
```

## Output Contract

- **stdout**: JSON object (`tool`, `target`, `summary`, `findings[]`).
- **stderr**: Input/usage errors and non-fatal warnings.
- **Exit codes**: `0` clean, `1` blocking findings, `2` usage/missing path.

## Workflow

1. Run `uv run scripts/audit_architecture.py <target_dir>`.
2. Cross-reference findings against `references/gate-rules.md`.
3. Copy `assets/ArchitectureTests.cs` to add executable `ArchUnitNET` rules in CI.
4. Report exact exit code and `file:line` findings.

## Bundled Resources

- Gate rules: [references/gate-rules.md](references/gate-rules.md)
- Scanner script: [scripts/audit_architecture.py](scripts/audit_architecture.py)
- ArchUnitNET template: [assets/ArchitectureTests.cs](assets/ArchitectureTests.cs)
