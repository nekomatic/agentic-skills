# Repository Hygiene Static Gate Rules

Distilled from cross-source engineering best practices and official documentation.

| Rule ID | Severity | Stage 3 Ref | Check | Remediation |
| --- | --- | --- | --- | --- |
| `HYG001` | `WARN` | Best Practice | `AGENTS.md > 200` lines | Trim to irreducible global invariants (~60--150L); move workflows to `SKILL.md` |
| `HYG002` | `WARN` | Best Practice | Missing root `.editorconfig` | Add Layer-1 `.editorconfig` (0 prompt tokens) |
| `HYG003` | `WARN` | Best Practice | Missing root `Directory.Build.props` | Centralize SDK analyzers and warnings-as-errors |
| `HYG004` | `ERROR` | Best Practice | Missing `.gitignore` | Copy `assets/.gitignore.dotnet` |
| `HYG005` | `WARN` | Best Practice | `.gitignore` missing `bin/`, `obj/`, or `.env` | Add missing ignore entries |
| `HYG006` | `ERROR` | Anti-Pattern | Over-broad `applyTo: '**/*.cs'` / `'**/*.json'` | Narrow globs (e.g., `**/*Controller.cs`) or use intent-routed `SKILL.md` |
| `HYG007` | `WARN` | Best Practice | Legacy `.sln` without modern `.slnx` solution file | Consider migrating to XML-based `.slnx` (`.NET 9/10` SDK) for cleaner PR diffs |
| `HYG008` | `WARN` | Best Practice | Missing root `Directory.Packages.props` (Central Package Management) | Enable CPM to pin NuGet versions centrally (audit inline overrides separately) |
| `HYG009` | `WARN` | Best Practice | `.NET 10` file-based app `#:package` directive missing explicit version pin | Pin `#:package Pkg@1.2.3` instead of floating `@*` or omitted versions |
