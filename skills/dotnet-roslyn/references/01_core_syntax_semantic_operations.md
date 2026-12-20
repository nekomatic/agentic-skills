# 01. Core Compilation Model: Syntax, Semantics & IOperation

Roslyn exposes three complementary representations of C# code. Picking the right
layer keeps analyzers accurate, fast, and immune to syntactic spelling tricks.

## Choosing the Right Layer

| Layer | Best For | Pitfall If Misused |
| --- | --- | --- |
| `SyntaxTree` / `SyntaxNode` | Formatting, trivia, `#pragma`, modifiers, generator `predicate` fast filtering | Breaks on aliases, `using static`, `global::`, and implicit conversions |
| `SemanticModel` | Resolving declared symbols, attributes, overloads, type assignability, speculative checks | Calling `GetSemanticModel` repeatedly in loops hurts IDE responsiveness |
| `IOperation` | Behavioral/dataflow rules (calls, property reads, object creation, binary ops, conversions) | Requires checking `OperationKind` and symbol equality carefully |

## Compilation-Start Symbol Caching

Never call `Compilation.GetTypeByMetadataName(...)` inside a per-node or
per-operation callback. Resolve well-known types **once** inside
`RegisterCompilationStartAction`, bail out early if the type is absent from the
compilation, and capture the resolved `INamedTypeSymbol` inside the inner
callback closure.

```csharp
context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
context.EnableConcurrentExecution();

context.RegisterCompilationStartAction(start =>
{
    var dateTimeType = start.Compilation.GetTypeByMetadataName("System.DateTime");
    if (dateTimeType is null)
    {
        return;
    }

    start.RegisterOperationAction(opContext =>
    {
        var prop = (IPropertyReferenceOperation)opContext.Operation;
        if (SymbolEqualityComparer.Default.Equals(prop.Property.ContainingType, dateTimeType) &&
            prop.Property.Name == "Now")
        {
            opContext.ReportDiagnostic(
                Diagnostic.Create(Rule, prop.Syntax.GetLocation(), "DateTime.Now"));
        }
    }, OperationKind.PropertyReference);
});
```

### Why `RegisterCompilationStartAction` Scales

- Runs once per compilation instead of tens of thousands of times per file.
- Automatically avoids registering callbacks when a referenced library (for
  example `System.Text.Json` or `Microsoft.EntityFrameworkCore`) is not even
  referenced by the project.
- Pairs cleanly with `EnableConcurrentExecution()` as long as captured state is
  immutable (or thread-safe like `ConcurrentDictionary`).

## Symbol Equality Rules

Always compare symbols with `SymbolEqualityComparer.Default` (or
`SymbolEqualityComparer.IncludeNullability` when nullable annotations affect the
rule). Never compare `symbol.ToDisplayString()` strings in hot paths, and never
use `object.Equals` or `==` directly on `ISymbol` references (`RS1024`).

- Use `SymbolEqualityComparer.Default` for type identity, method overrides, and
  interface implementation checks.
- Watch generic definitions: compare `type.OriginalDefinition` when matching
  `Task<T>` or `List<T>`.
- Watch implicit `this`, `using static`, type aliases (`using DT = System.DateTime;`),
  and `global::` qualifiers -- `IOperation` normalizes all of them cleanly.

## Key `IOperation` Patterns

- `OperationKind.Invocation`: Covers normal calls, extension methods (check
  `op.TargetMethod`), local function calls, and static calls.
- `OperationKind.PropertyReference`: Covers getter and setter accesses
  regardless of `using static` or qualification.
- `OperationKind.ObjectCreation`: Handles `new Foo()`, target-typed `new()`, and
  collection expressions where applicable.
- `OperationKind.Binary` / `OperationKind.Conversion`: Catches implicit
  conversions, string concatenation, and boxed value types.
- `op.IsImplicit`: Skip compiler-synthesized operations when reporting source
  locations so squiggles do not land on hidden spans.

## Speculative Symbol Checks (`GetSpeculativeSymbolInfo`)

When a `CodeFixProvider` or `CSharpSyntaxRewriter` proposes replacing a
fully-qualified name (for example `global::System.ArgumentNullException`) with a
short name (`ArgumentNullException`), verify that no local type or namespace
shadows the short name at that exact syntax position:

```csharp
var candidate = SyntaxFactory.ParseTypeName(shortName);
var info = semanticModel.GetSpeculativeSymbolInfo(
    position,
    candidate,
    SpeculativeBindingOption.BindAsTypeOrNamespace);

bool matchesTarget = SymbolEqualityComparer.Default.Equals(info.Symbol, targetSymbol);
```

If `matchesTarget` is `false`, emit the `global::`-qualified form. This avoids
both noisy `global::` diffs everywhere and silent symbol-shadowing bugs.

## Cancellation Discipline

Always pass `context.CancellationToken` into any `SemanticModel`, `SyntaxTree`,
or helper API that accepts a `CancellationToken`. Check
`ct.ThrowIfCancellationRequested()` inside loops that walk syntax subtrees or
type hierarchies. Never catch and swallow `OperationCanceledException`.
