# NuGet Library Authoring, Binary Compatibility & Trusted Publishing (.NET 8--10)

- **Domain**: `cli-workers-and-library-engineering` (Stage 3)
- **Target Scope**: `.NET 8.0`, `.NET 9.0`, `.NET 10.0` (`C# 12 / 13 / 14`) -- excludes post-.NET 10 previews and `LangVersion=preview`
- **Side**: Shared / Library & SDK Authoring (NuGet packages, Roslyn source generators, MSBuild tooling)
- **Justification Rubric**: [`../methodology.md`](../../methodology.md) (5-Pillar Rubric)
- **Primary Evidence**: `INV-015/04` (`P01`--`P14`) (`dotnet/sourcelink @ ec081bf` MIT, `Sergio0694/PolySharp @ 3cf93c5` MIT, `dotnet/roslyn-analyzers @ 4e301e9` archived)
- **License Hygiene**: MIT upstreams distilled into minimal original snippets; `dotnet/roslyn-analyzers` cited strictly as an archived shell warning (`P14`).

---

## 1. Context & When to Apply

Apply this document whenever authoring, versioning, packing, or auditing a
reusable `.NET <= 10` class library, SDK, Roslyn source generator, or MSBuild
task distributed via NuGet (public or internal feed). It governs binary and
source compatibility across releases, Native AOT / trimming safety,
reproducible `SourceLink` + `.snupkg` debugging, downlevel `PolySharp`
polyfills, and strict separation between the **`public` exported API surface**
and **`internal sealed` implementation details**.

---

## 2. Decision & Justification Matrix (`[+]`, `[ ]`, `[-]`)

| ID | Status | Decision Summary | 5-Pillar Rationale Summary |
| --- | --- | --- | --- |
| `BP-01` | `[+]` | Multi-target `net8.0;net9.0;net10.0` with strict compiler & analyzer baseline (`Nullable`, `TreatWarningsAsErrors`, `Features=strict`) | `[P1/P4]` Eliminates runtime TFM drift, null-safety gaps, and warning creep (`PolySharp` `P01`) |
| `BP-02` | `[+]` | Enforce API & binary compatibility via `PublicApiAnalyzers` (`RS0016`/`RS0017`) + `EnablePackageValidation` (`ApiCompat`) | `[P1/P4/P5]` Blocks accidental breaking changes and undeclared public surface leaks (`P11`) |
| `BP-03` | `[+]` | Enable deterministic CI builds, `SourceLink`, portable PDBs (`PublishWindowsPdb=false`), and `.snupkg` symbols | `[P2/P4/P5]` Reproducible builds, step-into debugging, verifiable provenance (`sourcelink` `P03`/`P04`) |
| `BP-04` | `[+]` | Declare `IsTrimmable`, `IsAotCompatible`, and `EnableTrimAnalyzer` on runtime libraries | `[P3/P4]` Guarantees downstream Native AOT / trimmed consumers stay warning-free (`P11`) |
| `BP-05` | `[+]` | Ship `PolySharp` with `EnforceExtendedAnalyzerRules=true`, `internal` polyfill verification, and `EquatableArray<T>` options | `[P2/P3/P4]` Zero runtime overhead for downlevel C# features without polluting public APIs (`P02`/`P05`/`P06`) |
| `BP-06` | `[+]` | Apply SemVer, scoped `InternalsVisibleTo` (tests only), complete NuGet metadata (`README`, icon, SPDX), and OIDC Trusted Publishing | `[P2/P4/P5]` Least-privilege publishing, clear license obligations, controlled test coupling (`P03`/`P09`/`P11`) |
| `CP-01` | `[ ]` | Validate MSBuild analyzer options inside `IIncrementalGenerator` (`dotnet/roslyn#64213` workaround) | `[P1/P4]` Works around missing MSBuild-property diagnostic hook in Roslyn; re-evaluate on newer SDKs (`P07`) |
| `CP-02` | `[ ]` | Package source-only tooling (`IncludeBuildOutput=false`) or `[MSBuildMultiThreadableTask]` tasks | `[P3/P4]` Appropriate for MSBuild/build-time packages; keep zero runtime `lib/` leakage (`P08`/`P10`) |
| `CP-03` | `[ ]` | Targeted `NU5128` suppression *only* when a package intentionally ships analyzers/tools with no `lib/` asset | `[P4/P5]` Isolates target-framework packaging warnings without hiding real dependency errors (`P13`) |
| `AP-01` | `[-]` | Setting `LangVersion=preview` in published production libraries | `[P1/P4]` Exposes consumers and maintainers to unfinalized syntax and compiler churn (`P12`) |
| `AP-02` | `[-]` | Broad `<NoWarn>`, unscoped `InternalsVisibleTo`, or leaking `internal` helpers/polyfills as `public` | `[P2/P4]` Masks real bugs, locks down internal refactoring, breaks consumer type resolution (`P02`/`P09`/`P13`) |
| `AP-03` | `[-]` | Shipping reflection-heavy APIs without `IsAotCompatible` or citing archived `dotnet/roslyn-analyzers` | `[P3/P4/P5]` Breaks trimmed/AOT apps; stale fork misses current SDK `NetAnalyzers` (`P14`) |
| `AP-04` | `[-]` | Long-lived NuGet API keys, missing `SourceLink`/`.snupkg`, or mutable/`null!` public DTO contracts | `[P1/P2/P4]` High credential-theft blast radius, opaque crashes, fragile consumer contracts |

---

## 3. Recommended Best Practices (`[+]`) & Conditional Patterns (`[ ]`)

### `[+] BP-01`: Multi-Targeting (`net8.0;net9.0;net10.0`) & Strict Baseline
- **Why Best Practice**: Shipping explicit TFMs lets libraries unlock `.NET 9/10` APIs (`Lock`, `SearchValues`, `ReadOnlySpan` overloads) cleanly while serving `.NET 8` LTS consumers without forcing lowest-common-denominator fallbacks. Pairing `<Nullable>enable</Nullable>`, `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`, `<AnalysisLevel>latest</AnalysisLevel>`, `<EnforceCodeStyleInBuild>true</EnforceCodeStyleInBuild>`, and `<Features>strict</Features>` catches unannotated contracts immediately (`Sergio0694/PolySharp @ 3cf93c5`, `Directory.Build.props` L6--L28).
- **Why Not Alternatives**: Targeting only `netstandard2.0` hides modern zero-copy APIs and forces unnecessary allocations; leaving warnings non-fatal causes gradual analyzer rot.

### `[+] BP-02`: `PublicApiAnalyzers` (`RS0016`/`RS0017`) + `EnablePackageValidation` (`ApiCompat`)
- **Why Best Practice**: `PublicApiAnalyzers` tracks every public member in `PublicAPI.Shipped.txt` and `PublicAPI.Unshipped.txt` (`RS0016` flags undeclared additions; `RS0017` flags removals/changes). `EnablePackageValidation` compares every packed TFM against `PackageValidationBaselineVersion` and across TFMs inside the same `.nupkg` -- catching signature, nullability, and binary breaks automatically before push (`INV-015/04` `P11`).
- **Why Not Alternatives**: Relying solely on PR code review routinely misses subtle breaking changes (optional parameter defaults, struct layout changes, moved namespaces, or missing overloads on one TFM).

### `[+] BP-03`: Deterministic Builds, `SourceLink`, Portable PDBs & `.snupkg`
- **Why Best Practice**: Deterministic builds (`Deterministic=true`, `ContinuousIntegrationBuild=true` on CI) normalize source paths and timestamps so identical commits produce reproducible binaries. `SourceLink` (`PublishRepositoryUrl=true`, `EmbedUntrackedSources=true`) plus portable PDBs (`PublishWindowsPdb=false`, `IncludeSymbols=true`, `SymbolPackageFormat=snupkg`) let consumers debug straight into exact pinned source commits without leaking local CI usernames or drive letters (`dotnet/sourcelink @ ec081bf`, `src/Directory.Build.props` L7--L13; `PolySharp @ 3cf93c5`, `Directory.Build.props` L51--L77).
- **Why Not Alternatives**: Legacy Windows `.pdb` files break cross-platform debugging and inflate packages; omitting `.snupkg` forces consumers to rely on decompilers during production triage.

### `[+] BP-04`: `IsTrimmable`, `IsAotCompatible` & `EnableTrimAnalyzer`
- **Why Best Practice**: Declaring `<IsTrimmable>true</IsTrimmable>`, `<IsAotCompatible>true</IsAotCompatible>`, and `<EnableTrimAnalyzer>true</EnableTrimAnalyzer>` runs Roslyn's trim/AOT analyzer directly during library builds so downstream Native AOT apps consume the package with zero `IL2026`/`IL3050` surprises (`INV-015/04` `P11`).
- **Why Not Alternatives**: Testing trimming only in a consumer app shifts discovery too late and leaves transitive reflection defects unattributed.

```xml
<!-- Minimal canonical multi-targeted, AOT-ready NuGet library .csproj (P01, P03, P04, P11) -->
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFrameworks>net8.0;net9.0;net10.0</TargetFrameworks>
    <Nullable>enable</Nullable>
    <Features>strict</Features>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
    <AnalysisLevel>latest</AnalysisLevel>
    <EnforceCodeStyleInBuild>true</EnforceCodeStyleInBuild>

    <EnablePackageValidation>true</EnablePackageValidation>
    <PackageValidationBaselineVersion>1.0.0</PackageValidationBaselineVersion>
    <IsTrimmable>true</IsTrimmable>
    <IsAotCompatible>true</IsAotCompatible>
    <EnableTrimAnalyzer>true</EnableTrimAnalyzer>

    <Deterministic>true</Deterministic>
    <ContinuousIntegrationBuild Condition="'$(CI)' == 'true'">true</ContinuousIntegrationBuild>
    <PublishRepositoryUrl>true</PublishRepositoryUrl>
    <EmbedUntrackedSources>true</EmbedUntrackedSources>
    <PublishWindowsPdb>false</PublishWindowsPdb>
    <IncludeSymbols>true</IncludeSymbols>
    <SymbolPackageFormat>snupkg</SymbolPackageFormat>

    <PackageLicenseExpression>MIT</PackageLicenseExpression>
    <PackageReadmeFile>README.md</PackageReadmeFile>
    <PackageIcon>icon.png</PackageIcon>
  </PropertyGroup>
</Project>
```

### `[+] BP-05`: `PolySharp` Downlevel Polyfills & `internal`-Default Enforcement
- **Why Best Practice**: `PolySharp` (`netstandard2.0` source generator, `EnforceExtendedAnalyzerRules=true`, `PackSymbols=false`, `PrivateAssets="all"`) unlocks modern C# attributes (`RequiredMember`, `SetsRequiredMembers`, `CallerArgumentExpression`) on downlevel targets with **zero runtime dependency** (`PolySharp @ 3cf93c5`, `PolySharp.SourceGenerators.csproj` L4--L53). An MSBuild target (`ValidatePolyfillTypeAccessibility`) verifies emitted polyfills stay `internal`, preventing diamond type collisions across consumer assemblies (`P02`). Its generator state uses immutable `internal sealed record` models with `EquatableArray<string>` (`P06`).
- **Why Not Alternatives**: Hand-writing `public` polyfill types causes `CS0433` ambiguous type collisions whenever two packages define the same attribute.

### `[+] BP-06`: Clean `public` SDK Surface vs. `internal sealed`, SemVer & OIDC Trusted Publishing
- **Why Best Practice**: Keep `public` strictly on documented, `PublicAPI.Shipped.txt`-tracked types; mark all parsing engines, validators, and helpers `internal sealed`. Scope `<InternalsVisibleTo>` exclusively to unit-test assemblies (`dotnet/sourcelink @ ec081bf`, `Microsoft.SourceLink.Common.csproj` L16--L19). Ship complete NuGet metadata (`README.md`, `icon.png`, SPDX `PackageLicenseExpression`), enforce SemVer (increment major on breaking API changes), and publish via **NuGet OIDC Trusted Publishing** (short-lived workload tokens from GitHub Actions / Azure Pipelines, zero static API keys).
- **Why Not Alternatives**: Static NuGet API keys leak via CI logs or forgotten rotation; blanket `public` classes lock every internal detail into a breaking-change commitment forever.

```csharp
// Original minimal .NET 8-10 SDK boundary: public contract vs internal sealed engine
namespace Contoso.TagParser;

/// <summary>Exported public SDK result type (tracked in PublicAPI.Unshipped.txt).</summary>
public readonly record struct ParsedTag(string Key, string Value);

/// <summary>Exported public SDK entry point (zero-copy ReadOnlySpan input, zero null!).</summary>
public static class TagReader
{
    public static bool TryParse(ReadOnlySpan<char> input, out ParsedTag tag) =>
        TagParserEngine.TryParseCore(input, out tag);
}

// Implementation detail stays strictly internal sealed and free to refactor without SemVer major bump
internal sealed class TagParserEngine
{
    internal static bool TryParseCore(ReadOnlySpan<char> input, out ParsedTag tag)
    {
        int sep = input.IndexOf(':');
        if (sep <= 0 || sep >= input.Length - 1)
        {
            tag = default;
            return false;
        }

        ReadOnlySpan<char> key = input[..sep].Trim();
        ReadOnlySpan<char> value = input[(sep + 1)..].Trim();
        if (key.IsEmpty || value.IsEmpty)
        {
            tag = default;
            return false;
        }

        tag = new ParsedTag(key.ToString(), value.ToString());
        return true;
    }
}
```

### `[ ] CP-01`: MSBuild Analyzer-Option Diagnostics via `IIncrementalGenerator`
- **Apply Only When**: A source generator validates user-supplied MSBuild properties (`CompilerVisibleProperty`) and needs to emit diagnostics during compilation (`dotnet/roslyn#64213` workaround in `PolySharp @ 3cf93c5`, `InvalidPolySharpMSBuildOptionAnalyzer.cs` L15--L32).
- **Do NOT Apply When**: Standard `DiagnosticAnalyzer` syntax/symbol checks suffice.
- **Why Conditional**: `IIncrementalGenerator` executes during build with compilation overhead; keep the provider strictly cached and value-equatable (`internal sealed record` + `EquatableArray<string>`).

### `[ ] CP-02`: Source-Only Tooling & Multi-Threadable MSBuild Tasks
- **Apply Only When**: Authoring build-time MSBuild task packages (`[MSBuildMultiThreadableTask]` on `public sealed class` task entry points, `IncludeBuildOutput=false` for analyzer/source-only packages; `dotnet/sourcelink @ ec081bf`, `GetSourceLinkUrl.cs` L16--L27, `Microsoft.SourceLink.Tools.Package.csproj` L8--L17).
- **Do NOT Apply When**: Shipping normal runtime libraries that belong in `lib/<tfm>/`.
- **Why Conditional**: Build-time packages execute inside MSBuild / compiler hosts with full user privileges; isolate PR CI and add conditional downlevel `PackageReference` guards strictly where `TargetFrameworkIdentifier != '.NETCoreApp'`.

### `[ ] CP-03`: Scoped `NU5128` Suppression for Non-`lib/` Tooling Packages
- **Apply Only When**: A package intentionally contains only `build/`, `tools/`, or `analyzers/dotnet/cs/` assets with no `lib/` DLL (`dotnet/sourcelink @ ec081bf`, `Microsoft.SourceLink.Tools.Package.csproj` L12--L13).
- **Do NOT Apply When**: Any package expected to be referenced as a compile/runtime assembly (suppressing `NU5128` globally hides broken target-framework asset groups!).
- **Why Conditional**: Must stay scoped to the single tooling `.csproj` with an inline justification comment.

---

## 4. Non-Best-Practices & Anti-Patterns (`[-]`)

### `[-] AP-01`: `LangVersion=preview` in Published Production Libraries
- **What It Looks Like**: `<LangVersion>preview</LangVersion>` in `Directory.Build.props` (`PolySharp @ 3cf93c5`, `Directory.Build.props` L4; `sourcelink @ ec081bf`, `src/Directory.Build.props` L6).
- **Why It Is a Bad Practice**: Preview compiler behavior shifts across SDK patches, risks exposing unfinalized syntax expectations to contributors, and complicates LTS servicing on `.NET 8/9/10`.
- **Replace With**: Pin the highest GA language version matching the SDK (`12.0` / `13.0` / `14.0`, or `latest` on GA SDKs) and reserve `preview` strictly for isolated experiment branches.

### `[-] AP-02`: Broad `<NoWarn>`, Unscoped `InternalsVisibleTo`, or `public` Polyfills
- **What It Looks Like**: Solution-wide `<NoWarn>$(NoWarn);NU5128;IL2026;RS0016</NoWarn>`, exposing `internal` helpers or `PolySharp` types as `public`, or granting `InternalsVisibleTo` to downstream app/product assemblies.
- **Why It Is a Bad Practice**: Suppressing `RS0016`/`IL2026` blinds API/AOT gates; `public` polyfills cause `CS0433` collisions across NuGet graphs; non-test `InternalsVisibleTo` turns private types into de facto public ABI.
- **Replace With**: Keep polyfills/helpers `internal` (verified by MSBuild target `P02`), narrow `InternalsVisibleTo` strictly to test projects (`P09`), and scope any justified suppression to a single line or `.csproj`.

### `[-] AP-03`: Unchecked Reflection APIs & Archived `dotnet/roslyn-analyzers`
- **What It Looks Like**: Shipping `Type.GetMethod` / `Assembly.GetTypes()` without `[DynamicallyAccessedMembers]` or `IsAotCompatible`, or referencing local/archived `dotnet/roslyn-analyzers` (`archive @ 4e301e9`, empty shell with no `src/`).
- **Why It Is a Bad Practice**: Crashes trimmed and Native AOT consumers at runtime (`MissingMethodException`, silent serializer gaps) and points teams to unmaintained analyzer builds.
- **Replace With**: Use source generators (`System.Text.Json` `JsonSerializerContext`, `Mapperly`, `PolySharp`), enable `IsAotCompatible=true` + `EnableTrimAnalyzer=true`, and use built-in SDK `NetAnalyzers` (`AnalysisLevel=latest`) plus maintained `PublicApiAnalyzers`.

### `[-] AP-04`: Static NuGet API Keys, Missing Symbols & Mutable/`null!` Public Contracts
- **What It Looks Like**: Storing long-lived NuGet push API keys in repo secrets, publishing `.nupkg` without `SourceLink`/`.snupkg`, or exposing mutable `{ get; set; }` DTOs and `null!` defaults in public APIs.
- **Why It Is a Bad Practice**: Leaked keys enable supply-chain package takeover; missing symbols destroy consumer debuggability; mutable/`null!` public types invite race conditions and hidden `NullReferenceException`s.
- **Replace With**: Configure **OIDC Trusted Publishing**, emit deterministic `SourceLink` + `.snupkg` artifacts, and expose immutable `public readonly record struct` / `public sealed record` contracts with `required init` and `Try*` / `Result<T, E>` patterns.

---

## 5. Production Hardening & Review Checklist

- `[ ]` Multi-targeting explicitly covers supported GA TFMs (`net8.0;net9.0;net10.0`, no post-.NET 10 monikers, no `LangVersion=preview`).
- `[ ]` `<Nullable>enable</Nullable>`, `<Features>strict</Features>`, `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`, and `<AnalysisLevel>latest</AnalysisLevel>` enabled.
- `[ ]` `PublicApiAnalyzers` (`RS0016`/`RS0017`) checked in (`PublicAPI.Shipped.txt` / `Unshipped.txt`) and `EnablePackageValidation=true` passes against `PackageValidationBaselineVersion`.
- `[ ]` `<IsTrimmable>true</IsTrimmable>`, `<IsAotCompatible>true</IsAotCompatible>`, and `<EnableTrimAnalyzer>true</EnableTrimAnalyzer>` build with zero `IL2026`/`IL3050` warnings.
- `[ ]` Deterministic CI builds (`ContinuousIntegrationBuild=true`), `SourceLink` (`PublishRepositoryUrl=true`, `EmbedUntrackedSources=true`), portable PDBs (`PublishWindowsPdb=false`), and `.snupkg` verified.
- `[ ]` `PolySharp` / embedded helper types verified `internal` (zero accidental `public` leaks); `InternalsVisibleTo` scoped strictly to test assemblies.
- `[ ]` Public API contracts are immutable (`readonly record struct` / `sealed record` / `IReadOnlyList<T>`), zero-copy where hot (`ReadOnlySpan<T>`), and contain zero `null!` / `default!` / `!.`.
- `[ ]` NuGet metadata includes `README.md`, `icon.png`, SPDX `PackageLicenseExpression`, and releases publish via **OIDC Trusted Publishing** (no static API keys).

---

## 6. Source Citations

- Methodology & 5-Pillar Rubric: [`../methodology.md`](../../methodology.md)
- Primary Investigation: `INV-015/04` (`04-nuget-library-authoring-and-existing-skills-audit.md`, `P01`--`P14`)
- Attributed Upstream Repos:
  - `Sergio0694/PolySharp` (`main @ 3cf93c5`, MIT): `Directory.Build.props`, `src/PolySharp.SourceGenerators/PolySharp.SourceGenerators.csproj`, `Models/GenerationOptions.cs`, `InvalidPolySharpMSBuildOptionAnalyzer.cs`
  - `dotnet/sourcelink` (`main @ ec081bf`, MIT): `src/Directory.Build.props`, `src/SourceLink.Common/Microsoft.SourceLink.Common.csproj`, `src/SourceLink.GitHub/GetSourceLinkUrl.cs`, `src/SourceLink.Tools/Microsoft.SourceLink.Tools.Package.csproj`
  - `dotnet/roslyn-analyzers` (`archive @ 4e301e9`): archived empty shell (`P14`)
