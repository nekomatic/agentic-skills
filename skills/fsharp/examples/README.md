# Examples

Minimal, original F# 8/9/10 (`.NET 10`) reference skeletons showing how the patterns
from `references/` wire together across `.fsproj` flags, domain types, CE builders,
async workflows, and HTTP handlers. These files are **static reference skeletons** --
they intentionally omit NuGet lockfiles and test projects, and must not be claimed as
compiled or executed without building inside a real `.NET 8/9/10` host project.

All `.fsproj` examples strictly cap `<TargetFramework>net10.0</TargetFramework>` and
enable `<Nullable>enable</Nullable>`, `<WarningLevel>5</WarningLevel>`,
`<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`, and `<WarnOn>FS0052</WarnOn>`.

| Folder | Pairs with reference | Key patterns shown |
| --- | --- | --- |
| `railway_validation_ce/` | `references/01_core_railway_ces_and_validation.md` and `references/02_types_nullness_voption_and_numerics.md` | `[<Struct>]` single-case DUs, `[<Measure>]`, `voption`, strict `string \| null`, `inline` + `[<InlineIfLambda>]` `ResultBuilder`, `ResizeArray` non-`O(N^2)` batch validation |
| `giraffe_web_api/` | `references/04_web_giraffe_and_falco_pipelines.md` and `references/05_interop_fsi_style_and_hardening.md` | Minimal typed HTTP handler pipeline, startup DI wiring (`ValidateOnBuild`), fixed canonical `406`/error messages, `RegexOptions.NonBacktracking` + timeout validation, `%2F` path canonicalization |
| `taskresult_statemachine/` | `references/03_async_taskresult_and_statemachines.md` and `references/02_types_nullness_voption_and_numerics.md` | Explicit `CancellationToken` async `Task<Result<_, _>>` orchestration, safe `Guid.TryParse` / `tryToGuid`, `Nullable.HasValue` range guard, and boundary `Option.ofNull` conversion |

Read each example top-to-bottom alongside its matching reference. The reference
explains *why*; the example shows *how the pieces line up* without sacrificing
strict nullness, allocation discipline, or security invariants.
