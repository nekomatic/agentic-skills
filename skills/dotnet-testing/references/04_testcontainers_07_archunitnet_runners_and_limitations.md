# ArchUnitNET Multi-Runner Setup and Known Limitations

Provenance: `TNG/ArchUnitNET` (`65245f6`, Apache-2.0): `ArchUnitNET.xUnitV3`, `ArchUnitNET.TUnit`, `documentation/docs/limitations/constant_fields.md`, `debug_artifacts.md`.

## 1. xUnit v3 Integration (`ArchUnitNET.xUnitV3`)

Use `.Check(SolutionArchitecture.Model)` from the runner-specific extension package so failure diagnostics integrate natively with the test runner.

```csharp
using ArchUnitNET.xUnitV3;
using static ArchUnitNET.Fluent.ArchRuleDefinition;

public sealed class ArchitectureTests
{
    [Fact]
    public void Domain_HasNoDependencyOnInfrastructure()
    {
        BoundaryRules.DomainMustNotDependOnOuterLayers()
            .Check(SolutionArchitecture.Model);
    }
}
```

## 2. TUnit Integration (`ArchUnitNET.TUnit`)

On `.NET 8/9/10` with TUnit, swap only the namespace import and `[Test]` attribute -- rule definitions stay identical.

```csharp
using ArchUnitNET.TUnit;

public sealed class TUnitArchitectureTests
{
    [Test]
    public void Repositories_StayInInfrastructure()
    {
        BoundaryRules.RepositoriesShouldImplementMarker()
            .Check(SolutionArchitecture.Model);
    }
}
```

`MSTestV4` (`ArchUnitNET.MSTestV4`) and `NUnit` (`ArchUnitNET.NUnit`) follow the same `.Check(architecture)` pattern.

## 3. Constant-Field Blind Spot (IL Inlining)

As documented in `TNG/ArchUnitNET`'s `constant_fields.md`, the C# compiler inlines `public const` fields directly at call sites (e.g., `ldstr`). No metadata reference to the defining type exists in IL, so `GetTypeDependencies` and `NotDependOnAny(...)` cannot detect cross-layer `const` reads.

```csharp
// Type A defines:
public static class SecretConstants { public const string Header = "X-Internal"; }

// Type B compiles `var h = SecretConstants.Header;` into `ldstr "X-Internal"`.
// ArchUnitNET sees ZERO dependency from B -> SecretConstants!
```

Mitigation: enforce `const` cross-layer access rules with a Roslyn `DiagnosticAnalyzer` (source-level `IOperation`) or convert exported constants to `public static readonly` when assembly dependency auditing is required.

## 4. Handling Debug Artifacts and Empty-Set False Positives

- Always call `.WithoutRequiringPositiveResults` intentionally only when an empty layer is legitimate; by default, verify your predicate matches at least one type so a typo in a namespace string does not silently pass.
- Inspect `debug_artifacts.md` when a compiler-generated state machine or `<PrivateImplementationDetails>` type triggers unexpected violations.

## Checklist

- [+] Match the exact runner package (`xUnitV3`, `TUnit`, `MSTestV4`, `NUnit`).
- [+] Assert non-empty predicate matches so namespace renames cannot make rules pass vacuously.
- [+] Pair `ArchUnitNET` with Roslyn analyzers when `const` field coupling must be banned.
- [-] Never assume `NotDependOnAny` catches inlined `public const` string/numeric references.
