# Source-Generated Step Builders with `M31.FluentAPI` (.NET 8--10)

## Contents

- [1. Overview & Compile-Time Guarantees](#1-overview--compile-time-guarantees)
- [2. Annotating Immutable Contracts](#2-annotating-immutable-contracts)
- [3. Optional Members, Collections & Validation](#3-optional-members-collections--validation)
- [4. `M31.FluentAPI` vs Hand-Written Builders](#4-m31fluentapi-vs-hand-written-builders)
- [5. Best Practices & Packaging Checklist](#5-best-practices--packaging-checklist)

## 1. Overview & Compile-Time Guarantees

`M31.FluentAPI` (`M31.FluentApi` NuGet package) is a Roslyn source generator
that produces compile-time step-builder interfaces from annotated C# types.
Each method returns the next step's interface so required fields cannot be
omitted or set out of order. No runtime dependency is added because all builder
code is emitted at compile time.

## 2. Annotating Immutable Contracts

Declare target types with `init`-only properties and annotate step indices
starting from `0` (gaps are permitted for future insertions). Mark the class
`partial` when adding validation or domain helpers alongside generated code.

```csharp
using M31.FluentApi.Attributes;

namespace Example.Contracts;

[FluentApi]
internal sealed partial class CreateAccountRequest
{
    [FluentMember(0, "WithName")]
    internal string Name { get; init; } = string.Empty;

    [FluentMember(1, "WithEmail")]
    internal string Email { get; init; } = string.Empty;

    [FluentNullableMember(2, "InRegion")]
    internal string? Region { get; init; }

    [FluentMember(3, "WithMaxRetries")]
    internal int MaxRetries { get; init; } = 3;
}
```

Consumers call generated methods strictly in index order:

```csharp
CreateAccountRequest req = CreateCreateAccountRequest
    .WithName("Alice")
    .WithEmail("alice@example.com")
    .WithoutInRegion()
    .WithMaxRetries(5);
```

## 3. Optional Members, Collections & Validation

- Use `[FluentNullableMember]` for optional fields so callers explicitly choose
  between `WithX(value)` and `WithoutX()`.
- Use `[FluentCollection(step, "WithItem", "WithItems")]` with
  `IReadOnlyList<T>` properties (and `[FluentNullableCollection]` when optional)
  to keep built instances immutable.
- Use `[FluentMethod(step)]` for convenience branching methods that populate
  multiple properties at a given step.
- Step builders prove **presence and order**, not business invariants; invoke a
  `Validate()` method or ASP.NET Core / `DataAnnotations` validation after
  construction.

## 4. `M31.FluentAPI` vs Hand-Written Builders

| Aspect | `M31.FluentAPI` | Manual Builder |
| --- | --- | --- |
| Boilerplate | Attribute-driven source generation | ~20--50 lines per type |
| Step ordering | Compile-time interface chain | Runtime checks only |
| Runtime overhead | Zero (compile-time emission) | Zero |
| IntelliSense | Shows only valid next step | Shows all setters at once |

## 5. Best Practices & Packaging Checklist

- `[+]` Pin `M31.FluentApi` inside `Directory.Packages.props` (CPM) because
  emitted builder names and signatures can shift across generator versions.
- `[+]` Place `[FluentApi]` DTOs in a dedicated `Models` or `Contracts`
  namespace to keep generated `Create*` entry points organized.
- `[+]` Use `init`-only setters and `IReadOnlyList<T>` properties.
- `[+]` Never hand-edit generated `*.g.cs` files; inspect them read-only in
  IDE analyzer output or via `EmitCompilerGeneratedFiles`.
