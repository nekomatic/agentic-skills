---
name: dotnet-functional-and-bcl
description: >-
  Design and implement modern C# 12-14 functional cores, BCL utilities, validation,
  dependency injection, localization, business rules, and architecture specs on
  .NET 8, .NET 9, and .NET 10. USE FOR: C# 14 field/extension members, Lock, .slnx,
  CPM, CountBy/AggregateBy/Index/LeftJoin, OrderedDictionary, AlternateLookup,
  HybridCache, Guid.CreateVersion7, ErrorOr, Dunet unions, LanguageExt v5,
  CSharpFunctionalExtensions, Vogen, Mapperly, FluentValidation, Validot, Guard
  clauses, Keyed DI, Scrutor, Pure.DI, MediatR pipelines, NodaTime, TimeProvider,
  Humanizer, ICU MessageFormat, NRules, Peasy, Plastic, GoF/SOLID/VSA, MADR ADRs,
  EARS specs, and phased refactoring. DO NOT USE FOR: post-.NET 10 previews,
  ASP.NET Core middleware or YARP proxies, EF Core SQL tuning, lock-free SIMD or
  native interop, or non-.NET runtimes.
license: MIT
compatibility: .NET 8, .NET 9, .NET 10 (C# 12-14)
metadata:
  style: tech
  domain: functional-and-bcl
  target-tfm: net8.0-net10.0
---

# Modern .NET Functional Core, BCL & Design Reference (.NET 8--10)

This skill consolidates C# 12--14 language hygiene, modern BCL and caching APIs,
functional error handling, strongly typed value objects, compile-time mapping,
validation, dependency injection, time and localization, business rules engines,
architecture design, ADRs, EARS specifications, and phased refactoring checklists
for production `.NET 8`, `.NET 9`, and `.NET 10` applications.

## Version & API Boundary

- **Target frameworks**: `net8.0`, `net9.0`, and `net10.0` (`C# 12--14`)
  exclusively. Reject post-`.NET 10` preview TFMs and `C# 15` syntax.
- **Version-gated language and BCL APIs**:
  - Primary constructors, collection expressions (`[...]`), Keyed DI,
    `TimeProvider`, and `IValidateOptions<T>` with `ValidateOnStart`: `.NET 8+`.
  - `params ReadOnlySpan<T>`, `System.Threading.Lock`, `CountBy`, `AggregateBy`,
    `Index`, `OrderedDictionary<K, V>`, `GetAlternateLookup<T>`,
    `Guid.CreateVersion7()`, `HybridCache`, and `.slnx` SDK support: `.NET 9+`.
  - `field` accessor keyword, `extension(...)` member blocks, `LeftJoin`,
    `RightJoin`, and file-based apps (`dotnet run app.cs`): `.NET 10+`.
- **Package licensing & AOT boundaries**:
  - `MediatR`: v12.x remains Apache-2.0; v13+ uses a commercial license for
    enterprises. Prefer source-generated mediators, direct DI handlers, or
    explicit license review before adopting v13+.
  - `LanguageExt` v5 (`5.0.0-beta-*`): MIT, but beta APIs churn and lack an
    `IsAotCompatible` guarantee. Prefer `ErrorOr<T>` + `Dunet` for Native AOT.
  - `Scrutor`: explicit `Decorate<T, TDec>` stays AOT-friendly; reflection-based
    `Scan(...)` breaks trimming/Native AOT.
  - `NRules` / `Peasy` / `Plastic` / `Humanizer` / `Jeffijoe.MessageFormat` /
    `FluentValidation` / `Validot` / `Riok.Mapperly` / `Vogen` / `NodaTime`:
    pin stable MIT/Apache-2.0 releases compatible with `net8.0`--`net10.0`.
- **C# design hygiene**: Default concrete application types (`*Service`,
  `*Handler`, `*Validator`, `*Mapper`, `*Behavior`) to `internal sealed`. Avoid
  unflagged `null!`, `default!`, and `!.` suppressions. Favor immutable
  `sealed record`, `readonly record struct`, and `required init` DTOs, explicit
  `CancellationToken` propagation, `StringComparison.Ordinal*`, and
  `CultureInfo.InvariantCulture` on wire formats.

Read [00_baseline_csharp12_to_14_and_hygiene.md](references/00_baseline_csharp12_to_14_and_hygiene.md)
for the complete version matrix, solution hygiene baseline, and C# 12--14 rules.

## How to Use This Skill

1. Confirm the target TFM (`net8.0`, `net9.0`, or `net10.0`), deployment model
   (JIT vs. Native AOT), team FP fluency, and package-license policy first.
2. Open the **single most specific** reference file from the **Capability
   Index** below. Do not bulk-read every reference into context at once.
3. For end-to-end wiring shapes, inspect the matching folder under
   [examples/README.md](examples/README.md).
4. Before finishing any feature, refactor, or spec, walk the **Pre-Flight
   Checklist** at the end of this file.

## Mental Model (7 Invariants)

1. **Parse at the boundary; keep the core pure.** Convert untrusted strings,
   primitives, and external payloads once into validated value objects
   (`Vogen`, `readonly record struct`, `TryParse`). Keep domain logic free of
   I/O and wall-clock calls by accepting explicit values and timestamps.
2. **Make expected failures explicit types.** Reserve exceptions for truly
   unexpected faults and cancellation. Return `ErrorOr<T>`, `Dunet` `[Union]`
   records, `Result<T, E>`, or `Fin<T>` for domain outcomes and omit catch-all
   `_ =>` arms on closed unions so missing cases fail compilation.
3. **Never trade compile-time safety for runtime magic.** Prefer source
   generators (`Mapperly`, `Vogen`, `Pure.DI`, `Dunet`, `JsonSerializerContext`)
   and Keyed DI over reflection scanning, dynamic proxies, or runtime mappers.
4. **Shallow copies and implicit cultures hide silent bugs.** `record with`
   aliases nested mutable `List<T>`/`Dictionary<K, V>` properties. Default
   string comparisons break under `tr-TR` Turkish-I casing. Always store
   immutable collections in records and pass `Ordinal*` or `InvariantCulture`.
5. **Time and randomness are injected capabilities.** Use `TimeProvider`
   (`FakeTimeProvider`) for BCL services or `IClock` (`FakeClock`) for
   `NodaTime` zoned schedules. Use `RandomNumberGenerator.GetItems` for tokens
   and `Guid.CreateVersion7()` for sortable IDs.
6. **Start simple; layer only under real pressure.** Begin with boring stdlib
   and single-project Vertical Slice layout. Extract Clean/Hexagonal layers,
   CQRS mediators, rules engines, or durable workflows only when invariants or
   multiple delivery hosts justify the cost, and enforce boundaries with tests.
7. **Specs, ADRs, and refactors preserve behavior with bounds.** Write testable
   `EARS` requirements with numeric units, record rejected options in `MADR`
   ADRs using `RFC 2119` keywords, and refactor incrementally behind golden
   characterization tests.

## Capability Index

References are grouped by category prefix (`00_` baseline through `11_`
diagnostics). Load the one matching your immediate task.

### Baseline & Modern BCL (`00_`--`01_`)
- [00_baseline_csharp12_to_14_and_hygiene.md](references/00_baseline_csharp12_to_14_and_hygiene.md): C# 12--14 `field` and `extension(...)` blocks, `params ReadOnlySpan<T>`, `System.Threading.Lock`, primary-ctor `CS9124`, collection expressions, `.slnx`, CPM, `.NET 10` file-based apps, `PolySharp`, OIDC NuGet publishing, and `<NoWarn>` caps.
- [01_modern_bcl_linq_and_hybridcache.md](references/01_modern_bcl_linq_and_hybridcache.md): `.NET 9/10` LINQ (`CountBy`, `AggregateBy`, `Index`, `LeftJoin`, `RightJoin`), `OrderedDictionary<K, V>`, `GetAlternateLookup<ReadOnlySpan<char>>`, `SearchValues`, `Guid.CreateVersion7()`, `RandomNumberGenerator.GetItems`, `HybridCache` stampede caps/L2/`FakeTimeProvider`, `ArrayPoolBufferWriter<T>`, and bounded `StringPool`.

### Functional Core, Unions & FP Pipelines (`02_`--`03_`)
- [02_functional_core_erroror_dunet.md](references/02_functional_core_erroror_dunet.md): Functional Core/Imperative Shell style, `ErrorOr<T>` struct/errors/railway/`ProblemDetails`, `Dunet` union records/generics/HTTP/AST/serialization/exhaustiveness, and custom monadic LINQ (`Select`, 3-arg `SelectMany`, `Where`, async).
- [03_languageext_and_cfe_pipelines.md](references/03_languageext_and_cfe_pipelines.md): `CSharpFunctionalExtensions` (`Result`, `BindZip`, `Tap`, `Combine`, async `Finally`, hardened HTTP wrapper) and `LanguageExt` v5 (`Fin`, `Either`, `Validation` `Monoid<F>` safety, `Eff`, `Pipes`, `SourceT`, beta/AOT caveats).

### Value Objects, Mapping & Validation (`04_`--`05_`)
- [04_parse_dont_validate_vogen_mapperly.md](references/04_parse_dont_validate_vogen_mapperly.md): Parse-Don't-Validate boundary types, `Vogen` `[ValueObject<T>]`, `NormalizeInput`/`TryFrom`, EF Core `VogenEfCoreConverters` trap, STJ/Native AOT/OpenAPI/Orleans/Blazor notes, and `Mapperly` static mappers, `EnumMappingStrategy.ByName`, wrapper hooks, `[ObjectFactory]`, derived/generic/cycle mapping.
- [05_validation_fluentvalidation_validot_guards.md](references/05_validation_fluentvalidation_validot_guards.md): `FluentValidation` (sync/async rules, DI, ASP.NET notes, custom validators), `Validot` zero-allocation specification trees and localization, and `CommunityToolkit.Diagnostics` `Guard` clauses with `CallerArgumentExpression`.

### Dependency Injection & Mediation (`06_`)
- [06_di_keyed_scrutor_puredi_and_mediatr.md](references/06_di_keyed_scrutor_puredi_and_mediatr.md): Keyed DI, `IValidateOptions<T>` + `ValidateOnStart`, `IServiceScopeFactory`, `Scrutor` explicit `Decorate` vs. reflection `Scan`, `Pure.DI` compile-time AOT composition roots (gRPC/EF/testing), and `MediatR` licensing, commands/notifications, and pipeline behaviors.

### Time, Globalization & Formatting (`07_`)
- [07_nodatime_timeprovider_and_globalization.md](references/07_nodatime_timeprovider_and_globalization.md): `StringComparison.Ordinal*` and Turkish-I hazards, `CultureInfo.InvariantCulture`, `ISpanFormattable`, `NodaTime` types/DST resolvers/IANA TZDB/`IClock`/`FakeClock`, `TimeProvider`/`FakeTimeProvider`, `Humanizer`, and `Jeffijoe.MessageFormat` ICU pluralization/select.

### Business Rules & Domain Modeling (`08_`)
- [08_rules_domain_nrules_peasy_plastic.md](references/08_rules_domain_nrules_peasy_plastic.md): `NRules` forward-chaining Rete DSL, quantifiers, `ISessionFactory` vs. `ISession`, `Peasy` middle-tier services/commands/rules, and `Plastic` command validation/rollback pipelines with selection matrix.

### Architecture, Specs, Refactoring & Diagnostics (`09_`--`11_`)
- [09_architecture_gof_solid_and_vsa.md](references/09_architecture_gof_solid_and_vsa.md): GoF patterns mapped to modern C# and Keyed DI, SOLID/ISP/YAGNI, Vertical Slice vs. Clean/Hexagonal + `ArchUnitNET`, and brief conceptual overview of bounded Channels, Dataflow, actors, and durable workflows.
- [10_adr_madr_ears_and_refactoring.md](references/10_adr_madr_ears_and_refactoring.md): `MADR`/ADR template and `RFC 2119` constraints, `EARS` requirements syntax (`WHEN`/`WHILE`/`WHERE`/`IF...THEN`), and six-phase incremental refactoring pipeline checklists.
- [11_diagnostics_and_antipatterns.md](references/11_diagnostics_and_antipatterns.md): Consolidated triage table covering `CS9124`, `RMG*`, `IL2026`/`IL3050`, cache-key collisions, `Monoid<F>` `TypeLoadException`, DST shifts, Turkish-I bugs, and bad-to-good hardening diffs.

## Where to Look Inside This Skill

- [examples/README.md](examples/README.md): Index of four original `.NET 8--10` source skeletons (static reference code, not standalone buildable projects):
  - `examples/functional_dunet_erroror/` -- `Dunet` union + `ErrorOr` railway + pure Functional Core (`OrderResult.cs`, `OrderOutcome.cs`, `OrderWorkflow.cs`).
  - `examples/vogen_mapperly_hybridcache/` -- `Vogen` strongly typed ID, `Mapperly` static partial mapper, bounded `HybridCache` service (`CustomerDtos.cs`, `CustomerId.cs`, `CustomerMapper.cs`, `CustomerCacheService.cs`).
  - `examples/fluentvalidation_mediatr_pipeline/` -- `FluentValidation` validator, `MediatR` pipeline behavior, Keyed DI + `Options` validation (`CreateInvoiceCommand.cs`, `CreateInvoiceValidator.cs`, `ValidationBehavior.cs`, `ServiceRegistration.cs`).
  - `examples/nodatime_timeprovider_i18n/` -- `NodaTime` DST resolver, `TimeProvider` adapter, `ISpanFormattable` + `Ordinal` + ICU MessageFormat note (`BillingSchedule.cs`, `ClockAdapter.cs`, `InvoiceSummaryFormatter.cs`).

## Pre-Flight Checklist

- [ ] Target TFM is strictly `net8.0`, `net9.0`, or `net10.0` (zero post-`.NET 10` previews or `C# 15` syntax).
- [ ] Solution uses CPM (`Directory.Packages.props` with no inline `Version=` in `.csproj`) and zero broad `<NoWarn>` or un-restored `#pragma warning disable`.
- [ ] Concrete app types default to `internal sealed`; DTOs use immutable `sealed record`, `readonly record struct`, or `required init` with immutable collections.
- [ ] Zero unflagged `null!`, `default!`, or `!.` operators across domain and service code.
- [ ] Every external string, ID, or numeric input is parsed once at the boundary (`TryParse` / `Vogen.TryFrom` / validator).
- [ ] Expected failures return `ErrorOr<T>`, `Dunet` `[Union]`, or `Result<T, E>`; `Dunet` matches omit catch-all `_ =>` arms; `OperationCanceledException` is never swallowed.
- [ ] `Mapperly` mappers set `EnumMappingStrategy.ByName` and explicitly ignore server-owned write targets; persisted `Vogen` IDs register `[EfCoreConverter<T>]`.
- [ ] DI uses Keyed DI, `Pure.DI`, or explicit `Scrutor.Decorate` (no `Scrutor.Scan` under Native AOT); options call `ValidateOnStart()`.
- [ ] `MediatR` v13+ enterprise licensing or beta `LanguageExt` v5 AOT limits are explicitly reviewed before adoption.
- [ ] `HybridCache` keys are length-prefixed/delimited with `MaximumKeyLength` and `MaximumPayloadBytes` caps and `ReportTagMetrics = false` for high-cardinality tags.
- [ ] All string comparisons pass `StringComparison.Ordinal*`; wire formatting uses `CultureInfo.InvariantCulture`; tokens use `RandomNumberGenerator.GetItems`.
- [ ] Time logic injects `TimeProvider` or `IClock`; recurring local schedules use `NodaTime` IANA TZDB + explicit DST resolver.
- [ ] `CancellationToken` flows through every async method and pipeline behavior.
- [ ] Requirements use testable `EARS` clauses with numeric bounds; major trade-offs are recorded in `MADR` ADRs with rejected alternatives.
