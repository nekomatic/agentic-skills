# ArchUnitNET Layer Boundaries and PlantUML Rules

Provenance: `TNG/ArchUnitNET` (`65245f6`, Apache-2.0): `documentation/docs/guide/predicate/*.md`, `documentation/docs/guide/condition/*.md`, `ExampleTest/PlantUml/`.

## 1. Loading the Architecture Model Once

Scanning assemblies is CPU-bound; build the `Architecture` graph once as a `static readonly` field shared by all architecture rules.

```csharp
using ArchUnitNET.Domain;
using ArchUnitNET.Loader;
using static ArchUnitNET.Fluent.ArchRuleDefinition;

internal static class SolutionArchitecture
{
    public static readonly Architecture Model = new ArchLoader()
        .LoadAssemblies(
            typeof(Orders.Domain.Order).Assembly,
            typeof(Orders.Application.CreateOrder).Assembly,
            typeof(Orders.Infrastructure.OrdersDbContext).Assembly)
        .Build();

    public static readonly IObjectProvider<IType> DomainLayer =
        Types().That().ResideInNamespace("Orders.Domain", useRegularExpressions: false)
            .As("Domain Layer");

    public static readonly IObjectProvider<IType> ApplicationLayer =
        Types().That().ResideInNamespace("Orders.Application", useRegularExpressions: false)
            .As("Application Layer");

    public static readonly IObjectProvider<IType> InfrastructureLayer =
        Types().That().ResideInNamespace("Orders.Infrastructure", useRegularExpressions: false)
            .As("Infrastructure Layer");
}
```

## 2. Clean-Architecture Dependency and Naming Rules

Keep rule definitions declarative and failure messages explicit so PR authors know exactly which type violated the boundary.

```csharp
using ArchUnitNET.Fluent;
using static ArchUnitNET.Fluent.ArchRuleDefinition;

internal static class BoundaryRules
{
    public static IArchRule DomainMustNotDependOnOuterLayers() =>
        Types().That().Are(SolutionArchitecture.DomainLayer)
            .Should().NotDependOnAny(SolutionArchitecture.ApplicationLayer)
            .AndShould().NotDependOnAny(SolutionArchitecture.InfrastructureLayer)
            .Because("Domain models must remain persistence- and transport-agnostic.");

    public static IArchRule PublicDomainEntitiesShouldBeSealedOrAbstract() =>
        Classes().That().Are(SolutionArchitecture.DomainLayer)
            .And().ArePublic()
            .Should().BeSealed().OrShould().BeAbstract()
            .Because("Prevents unintended inheritance across module boundaries.");

    public static IArchRule RepositoriesShouldImplementMarker() =>
        Classes().That().HaveNameEndingWith("Repository")
            .Should().ResideInNamespace("Orders.Infrastructure");
}
```

## 3. Enforcing Rules Against a PlantUML Component Diagram

Keep architecture diagrams in sync with real compiled dependencies by loading a `.puml` specification and asserting conformance with `AdhereToPlantUmlDiagram`.

```csharp
using ArchUnitNET.Fluent;
using ArchUnitNET.Fluent.PlantUml;
using static ArchUnitNET.Fluent.ArchRuleDefinition;

public static IArchRule MatchesComponentDiagram(string pumlPath) =>
    Types().Should().AdhereToPlantUmlDiagram(pumlPath);
```

## Checklist

- [+] Cache `ArchLoader.LoadAssemblies(...).Build` once per test assembly.
- [+] Add `.Because(...)` rationale to every architectural rule for faster PR triage.
- [+] Store `.puml` architecture files alongside the test project and validate in CI.
- [-] Avoid using `ArchUnitNET` to enforce runtime business invariants (use unit/integration tests).
