# Diagnostics, Compiler Warnings & Anti-Pattern Triage (.NET 8--10)

## Contents

- [1. Compiler, Source-Gen & Analyzer Diagnostic Quick Reference](#1-compiler-source-gen--analyzer-diagnostic-quick-reference)
- [2. Runtime Failure & Security Triage Table](#2-runtime-failure--security-triage-table)
- [3. High-Impact Before/After Hardening Diffs](#3-high-impact-beforeafter-hardening-diffs)
- [4. Checklist](#4-checklist)

## 1. Compiler, Source-Gen & Analyzer Diagnostic Quick Reference

| Code | Source | Meaning | Fix |
| --- | --- | --- | --- |
| `CS9124` | C# compiler | Primary-ctor parameter captured AND copied to explicit field | Reference only the property/field (or only the parameter) |
| `CS8600`--`CS8625` | C# nullable | Possible null assignment/dereference | Fix flow with guards, `required init`, `Try*`, or `Option`/`ErrorOr` (never `null!`/`!.`) |
| `NU1008` | NuGet CPM | Inline `Version=` on `PackageReference` under CPM | Move version pin to `Directory.Packages.props` |
| `RMG012` / `RMG020` | `Mapperly` | Unmapped target/source member | Map explicitly or add `[MapperIgnoreTarget]` / `[MapperIgnoreSource]` |
| `VOG*` | `Vogen` | Invalid value object config or missing conversion | Check `[ValueObject<T>]` hooks and conversion flags |
| `IL2026` / `IL3050` / `IL2070` | Trimmer / AOT | Reflection/dynamic code unsafe for Native AOT | Replace with source generators (`Mapperly`, `Pure.DI`, `JsonSerializerContext`, `Dunet`) |
| `CA1304` / `CA1309` / `MA0074` | Analyzers | Missing `StringComparison` or `IFormatProvider` | Pass `StringComparison.Ordinal*` or `CultureInfo.InvariantCulture` |
| `VSTHRD002` | Threading | Synchronous wait (`.Result` / `.Wait()`) | Convert call chain to `async`/`await` with `CancellationToken` |

## 2. Runtime Failure & Security Triage Table

| Symptom | Root Cause | Fix |
| --- | --- | --- |
| EF Core crashes at startup on new `Vogen` ID | Missing `[EfCoreConverter<TId>]` on marker class | Register attribute + add EF model-build startup test |
| `TypeLoadException` in `LanguageExt` v5 `Validation<F, A>` | Custom `F` lacks `Monoid<F>` instance | Use `Error` / `Seq<Error>` (or `ErrorOr<T>`) |
| `InvalidOperationException` calling `ErrorOr.Value` | Accessed `.Value` when `IsError == true` | Use `.Match(...)` or check `IsError` first |
| `AsyncValidatorInvokedSynchronouslyException` | Calling `Validate()` on async `FluentValidation` rule | Call `await ValidateAsync(req, ct)` |
| Tenant A sees Tenant B's cached payload | Un-delimited key `$"order{tenant}{id}"` | Length-prefix `$"order:v1:{tenant.Length}:{tenant}:{id}"` |
| OTel metric series explode after enabling cache | `ReportTagMetrics = true` on user/entity ID tags | Set `ReportTagMetrics = false` |
| Auth check fails under `tr-TR` locale | `ToLower()` / `ToUpper()` Turkish-I conversion | `StringComparison.OrdinalIgnoreCase` |
| Scheduled job runs 1 hour off twice a year | `scheduledUtc.AddHours(24)` across DST | Advance `LocalDate` + `zone.ResolveLocal(..., resolver)` |
| `record` clones mutate each other | Mutable `List<T>` inside `record` copied with `with` | Store `ImmutableArray<T>` / `IReadOnlyList<T>` |
| Reset tokens / OTPs predictable | `Random.Shared` used for security tokens | `RandomNumberGenerator.GetItems` |
| Permanent heap growth parsing headers | Unbounded `string.Intern(untrusted)` | Bounded `StringPool(maxCapacity)` |
| `NRules` fires forever or corrupts across requests | Missing `NonRepeatable`/guard or singleton `ISession` | Guard predicate + singleton `ISessionFactory`, scoped `ISession` |

## 3. High-Impact Before/After Hardening Diffs

### Unchecked `ErrorOr.Value` vs. Safe `Match`

```diff
- var sku = ParseSku(raw);
- return sku.Value;
+ var sku = ParseSku(raw);
+ return sku.Match(
+     valid => valid.Value,
+     errors => $"invalid:{errors[0].Code}");
```

### Ambiguous Cache Key vs. Versioned Length-Prefixed Key

```diff
- string key = $"order{tenantId}{orderId}";
+ string key = $"order:v1:{tenantId.Length}:{tenantId}:{orderId}";
```

### Turkish-I Unsafe Case Folding vs. Ordinal Comparison

```diff
- bool isBearer = scheme.ToLower() == "bearer";
+ bool isBearer = scheme.Equals("Bearer", StringComparison.OrdinalIgnoreCase);
```

### DST-Blind `+24h` vs. IANA Calendar Advance

```diff
- DateTime next = scheduledUtc.AddHours(24);
+ LocalDateTime nextLocal = current.LocalDateTime.Date.PlusDays(1).At(current.LocalDateTime.TimeOfDay);
+ ZonedDateTime next = zone.ResolveLocal(nextLocal, jobPolicy);
```

## 4. Checklist

- [ ] Treat `CS9124`, `NU1008`, `IL2026`, `IL3050`, and `CA1304`/`CA1309` as blocking fixes, never `<NoWarn>` waivers.
- [ ] Run EF model-build startup tests whenever adding `Vogen` IDs.
- [ ] Verify every custom monad / `ErrorOr` / `Dunet` branch handles failures explicitly.
- [ ] Audit cache keys, token RNGs, locale comparisons, and DST math on every PR touching those paths.
