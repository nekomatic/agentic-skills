# 04. Incremental Source Generators Pipeline

## Contents

1. [Why `IIncrementalGenerator` Replaces `ISourceGenerator`](#1-why-iincrementalgenerator-replaces-isourcegenerator)
2. [`ForAttributeWithMetadataName` & Post-Init Attributes](#2-forattributewithmetadataname--post-init-attributes)
3. [Value-Equatable Models & `EquatableArray<T>`](#3-value-equatable-models--equatablearrayt)
4. [Combining Global Config & Deduplicating Steps](#4-combining-global-config--deduplicating-steps)
5. [Rules for `predicate` and `transform`](#5-rules-for-predicate-and-transform)

## 1. Why `IIncrementalGenerator` Replaces `ISourceGenerator`

Legacy `ISourceGenerator` re-runs across the entire compilation on every edit,
stalling IDE typing and breaking incremental caching. Always implement
`IIncrementalGenerator` and decorate the class with
`[Generator(LanguageNames.CSharp)]` on a `sealed` class targeting
`netstandard2.0`.

## 2. `ForAttributeWithMetadataName` & Post-Init Attributes

When codegen is triggered by a marker attribute, prefer
`context.SyntaxProvider.ForAttributeWithMetadataName(...)` over
`CreateSyntaxProvider(...)`. Roslyn indexes attribute metadata directly and
skips unrelated syntax trees completely.

If the marker attribute does not ship in a runtime NuGet assembly, emit it
once inside `RegisterPostInitializationOutput` so consumers need zero extra
runtime references.

```csharp
[Generator(LanguageNames.CSharp)]
public sealed class EndpointDescriptorGenerator : IIncrementalGenerator
{
    private const string AttributeFqn = "MyApp.Routing.GenerateEndpointDescriptorAttribute";

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        context.RegisterPostInitializationOutput(static ctx =>
            ctx.AddSource("GenerateEndpointDescriptorAttribute.g.cs", AttributeSource));

        var models = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                fullyQualifiedMetadataName: AttributeFqn,
                predicate: static (node, _) => node is ClassDeclarationSyntax,
                transform: static (ctx, ct) => ExtractModel(ctx, ct))
            .Where(static model => model is not null)
            .WithTrackingName("ExtractEndpoints");

        context.RegisterSourceOutput(models, static (spc, model) =>
        {
            if (model is not null)
            {
                EmitDescriptor(spc, model);
            }
        });
    }
}
```

### Always Attach `.WithTrackingName(...)`

Define step name constants (similar to a `GeneratorStepNames` static class) and
attach `.WithTrackingName(StepNames.ExtractEndpoints)` to every pipeline stage.
Tracking names make `CSharpGeneratorDriver` caching tests surgical and clear.

## 3. Value-Equatable Models & `EquatableArray<T>`

Roslyn decides whether to skip downstream generator steps by calling
`Equals` and `GetHashCode` on each pipeline output. **Three traps silently
destroy caching:**

1. Returning `SyntaxNode`, `SyntaxTree`, `SemanticModel`, `ISymbol`, or
   `Compilation` from `transform`. Not only does equality break on every edit,
   the generator pins entire compilation graphs in IDE memory.
2. Putting `ImmutableArray<T>`, `List<T>`, or `T[]` directly inside a `record`.
   Their default `Equals` uses **reference identity**, so two identical arrays
   compare unequal and force regeneration on every keystroke.
3. Holding non-deterministic collections (such as unsorted dictionaries) whose
   iteration order varies across runs.

Wrap sequences in a lightweight `readonly struct EquatableArray<T>` (and use an
`EquatableDictionary<TKey, TValue>` or sorted `EquatableArray<KeyValuePair>` if
you need keyed grouping):

```csharp
public readonly struct EquatableArray<T> : IEquatable<EquatableArray<T>>, IReadOnlyList<T>
    where T : IEquatable<T>
{
    private readonly ImmutableArray<T> _array;

    public EquatableArray(ImmutableArray<T> array) => _array = array;

    public int Count => _array.IsDefault ? 0 : _array.Length;
    public T this[int index] => _array[index];

    public bool Equals(EquatableArray<T> other) =>
        (_array.IsDefault && other._array.IsDefault) ||
        (!_array.IsDefault && !other._array.IsDefault &&
         _array.AsSpan().SequenceEqual(other._array.AsSpan()));

    public override bool Equals(object? obj) => obj is EquatableArray<T> other && Equals(other);

    public override int GetHashCode()
    {
        if (_array.IsDefault)
        {
            return 0;
        }

        unchecked
        {
            int hash = 17;
            foreach (var item in _array)
            {
                hash = (hash * 31) + item.GetHashCode();
            }

            return hash;
        }
    }

    public IEnumerator<T> GetEnumerator() =>
        ((IEnumerable<T>)(_array.IsDefault ? ImmutableArray<T>.Empty : _array)).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
```

Note: `System.HashCode` is not built into `netstandard2.0` without polyfills, so
a simple unchecked multiply-add hash works cleanly with zero extra dependencies.

## 4. Combining Global Config & Deduplicating Steps

- Read MSBuild properties (exposed via `<CompilerVisibleProperty>`) through
  `context.AnalyzerConfigOptionsProvider.Select((opts, _) => ...)` and project
  only the exact strings/booleans you need into a tiny value-equatable record.
- Prefer per-symbol `RegisterSourceOutput(models, ...)` over `.Collect()` when
  each output file depends on a single type. Using `.Collect()` forces a single
  aggregate step to invalidate whenever *any* attributed type changes.
- Only combine with `context.CompilationProvider` after extracting minimal
  metadata (for example `AssemblyName`, `LanguageVersion`); never pass raw
  `Compilation` into `RegisterSourceOutput`.
- When reporting diagnostics from a generator, store equatable `DiagnosticInfo`
  DTOs (rule ID, location span/line data, message args) alongside the model and
  call `spc.ReportDiagnostic(...)` in `RegisterSourceOutput`. Do not keep raw
  `Location` objects holding `SyntaxTree` references.

## 5. Rules for `predicate` and `transform`

- **`predicate`**: Strictly fast, allocation-free syntax checks (for example
  `node is ClassDeclarationSyntax c && c.Modifiers.Any(SyntaxKind.PartialKeyword)`).
- **`transform`**: Check `ct.ThrowIfCancellationRequested()`, inspect
  `ctx.TargetSymbol` and `ctx.Attributes`, and return an immutable DTO (or
  `null` on unsupported/invalid shapes).
- **Zero side effects**: Never read files, call the network, query environment
  variables, or read the system clock inside a generator (`RS1035`).
