# 04. Testing Generators & Proving Incremental Caching

Snapshot-testing generated text proves *what* a generator emits, not *whether*
it caches properly or *whether* its output compiles cleanly. Test all three:
**compilation validity**, **incremental step reasons**, and **output
determinism**.

## Enabling Step Tracking with `CSharpGeneratorDriver`

Create the driver once with `trackIncrementalGeneratorSteps: true`, run it on
`compilation1`, mutate the compilation (adding or replacing syntax trees), and
reuse the **same driver instance** on `compilation2`:

```csharp
var options = new GeneratorDriverOptions(
    disabledOutputs: IncrementalGeneratorOutputKind.None,
    trackIncrementalGeneratorSteps: true);

GeneratorDriver driver = CSharpGeneratorDriver.Create(
    generators: [new EndpointDescriptorGenerator().AsSourceGenerator()],
    driverOptions: options);

driver = driver.RunGenerators(compilation1);
var firstRun = driver.GetRunResult().Results[0];

// Add an unrelated file -- generator output MUST be Cached or Unchanged!
var compilation2 = compilation1.AddSyntaxTrees(
    CSharpSyntaxTree.ParseText("internal struct UnrelatedMarker { }", parseOptions));

driver = driver.RunGenerators(compilation2);
var secondRun = driver.GetRunResult().Results[0];
```

## Interpreting `IncrementalStepRunReason`

| Step Reason | Meaning | Expected on Unrelated Edit? |
| --- | --- | --- |
| `New` | Step executed for the first time | Run 1 only (bug on Run 2!) |
| `Cached` | Input equal to previous run; cached output reused | `[+]` Pass |
| `Unchanged` | Step ran, output equal to previous; downstream skipped | `[+]` Pass |
| `Modified` | Step ran and produced a different value | `[-]` Fail on unrelated edit |
| `Removed` | Previously tracked input disappeared | Only when deleting attributed type |

### Four Essential Caching Test Cases

1. **Adding an unrelated type** in a new syntax tree -> assert `Cached` (or
   `Unchanged`).
2. **Appending an unrelated member or comment** inside the same file -> assert
   `Cached` or `Unchanged` on the emission output step.
3. **Modifying an attributed target type** (for example changing a route string)
   -> assert `Modified` on the affected target while sibling attributed types
   stay `Cached`.
4. **Adding a second attributed type** -> assert the first type's output step
   stays `Cached` and only the new type reports `New`.

## Asserting Clean Compilation & Diagnostics

Do not stop at inspecting `GetRunResult().GeneratedTrees`. Call
`RunGeneratorsAndUpdateCompilation` and assert zero unexpected compiler errors:

```csharp
driver = driver.RunGeneratorsAndUpdateCompilation(
    compilation1,
    out var outputCompilation,
    out var generatorDiagnostics);

Assert.Empty(generatorDiagnostics);
Assert.Empty(outputCompilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error));
```

Also include tests for:

- **Determinism**: Two independent fresh `CSharpGeneratorDriver` runs over
  identical inputs (including reversed syntax-tree order) produce byte-for-byte
  identical `.g.cs` output.
- **Consumer edge cases**: Global namespace, nested partial classes, generic
  types, nullable annotations, keyword property names (`@event`, `@class`), and
  multiple attributes on one type.
- **Diagnostic paths**: Non-partial class or unsupported parameter type emits
  your custom diagnostic ID instead of throwing `AD0001`.

## Snapshot Verification (`Verify`)

Snapshot libraries (such as `Verify.SourceGenerators`) compare emitted `.g.cs`
files against committed `*.verified.cs` baselines inside the **test project**.
Pair snapshot tests with the caching assertions above -- a generator can pass
every snapshot diff while silently re-running on every keystroke due to an
unwrapped `ImmutableArray<T>`.

## Reference Assemblies & `ParseOptions`

Pass the same `LanguageVersion` and core BCL `MetadataReference`s (matching
`.NET 8`/`9`/`10`) used by real consumers. Passing only
`typeof(object).Assembly.Location` misses ASP.NET Core or `System.Text.Json`
types and causes false `CS0234` errors during `outputCompilation.GetDiagnostics()`.
