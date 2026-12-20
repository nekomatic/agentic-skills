# 05. Transpilers: GPU Shaders, Language Converters, OpenAPI & WASM

Concrete cross-target compilation patterns for `.NET 8--10`, highlighting
restricted-subset diagnostics, semantic parity traps, and build-time security.

## Cross-Target Compilation Matrix

| Approach | Input -> Output | Phase | AOT Safe | Key Trade-Off / Hazard |
| --- | --- | --- | --- | --- |
| Roslyn -> HLSL (`ComputeSharp`-style, MIT) | C# struct + `SemanticModel` -> HLSL / DXBC | Compile-time (Source Gen) | `[+]` Yes | Restricted unmanaged subset (no GC, no exceptions, no `await`) |
| Dual Roslyn (`CodeConverter`-style, MIT) | C# <-> VB .NET ASTs | Dev tooling | N/A | Overflow (`checked`), division (`/`), and case-sensitivity parity |
| MSIL -> GPU IR (`ILGPU`-style, UIUC/NCSA) | Compiled CIL + PDB -> CUDA/OpenCL/Metal/CPU | Runtime / JIT | `[ ]` IL inspection | Language-agnostic (.NET), harder source diagnostics than Roslyn |
| Static OpenAPI CLI (`NSwag`-style, MIT) | Checked-in JSON/YAML -> C# `HttpClient` / TS | Build-time CLI | `[ ]` Check serializer | **CRITICAL**: DLL-reflection mode executes build assembly |
| `ExpressionVisitor` (BCL) | `Expression<Func<T, bool>>` -> SQL/DSL | Runtime | `[ ]` Dynamic care | Never interpolate constants into SQL; watch client-eval |
| `[JSImport]` / `[JSExport]` (BCL) | Partial C# methods -> WASM/JS glue | Compile-time (Source Gen) | `[+]` WASM/AOT | Boundary marshaling cost; batch hot calls |

## GPU Shader Transpilation (HLSL Subset Pattern)

When targeting a shader or embedded execution model via a source generator:

- Declare shaders as `readonly partial struct` types with explicit thread-group
  and descriptor attributes.
- Validate every syntax node against an explicit allowlist: reject `await`,
  `foreach`, `fixed`, anonymous objects, exceptions, heap allocations, and
  `checked` contexts (when target arithmetic wraps).
- Continue walking (`base.Visit*`) after reporting an unsupported construct so
  developers get every diagnostic in a single compile.
- Guard every buffer index (`i < buffer.Length`) and cap dispatch radii/sizes
  to prevent GPU timeout/reset (TDR) crashes.
- Always dispose unmanaged GPU devices and buffers with `using`.

## Dual-Compilation Language Conversion (C# <-> VB .NET)

Converting between .NET languages reliably requires **two** Roslyn compilations
in memory:

1. **Source compilation**: Resolves overloads, extension methods, implicit
   conversions, and `Option Strict` / `checked` context.
2. **Target compilation**: Validates the generated AST, disambiguates
   case-insensitive collisions (`SymbolRenamer` pattern), and simplifies imports.

Preserve comments and `#if` directives using `SyntaxAnnotation` start/end line
markers mapped in reverse line order so leading trivia does not drift below
opening braces. Watch semantic parity pitfalls:

| Construct | VB .NET Default | C# Default | Safe Translation |
| --- | --- | --- | --- |
| Integer overflow | `checked` (throws) | `unchecked` (wraps) | Emit explicit `checked(...)` |
| Division `/` | Floating-point `double` | Integer truncation on `int / int` | Cast `(double)a / b` |
| String equality | Binary or `Option Compare Text` | Ordinal | Emit explicit `StringComparison` |
| Identifiers | Case-insensitive | Case-sensitive | Disambiguate colliding names |

## MSIL-to-GPU Kernels & License Notice

MSIL-based GPU compilers (such as `ILGPU`, **UIUC/NCSA license** -- preserve
copyright/permission notices when redistributing) compile uniform kernels across
C#, F#, and VB .NET:

- Always check `globalIndex < view.Length` before indexing `ArrayView1D`.
- Place `Group.Barrier()` **outside** divergent `if` branches so every thread in
  the group reaches the barrier (avoiding GPU deadlock).
- Run CPU accelerator backends in CI so kernel tests stay reproducible without
  physical GPUs.
- Call `accelerator.Synchronize()` before reading or disposing buffers.

## Static Spec-First OpenAPI Codegen (`NSwag` Pattern)

Generate HTTP clients solely from **committed, versioned OpenAPI JSON/YAML
specs** (`fromDocument`) inside unprivileged CI steps:

- Configure `"jsonLibrary": "SystemTextJson"` and
  `"generateNullableReferenceTypes": true`.
- Set `"injectHttpClient": true` and `"disposeHttpClient": false`, then wire
  the generated client with `AddHttpClient<TInterface, TClient>` and
  `AddStandardResilienceHandler()`.
- Match target runtime explicitly (`Net80`, `Net90`, or `Net100` -- never
  post-`.NET 10` preview samples).
- **Never** run DLL-reflection Swagger extraction against untrusted PR builds or
  mutable remote URLs during release builds.

## Parameterized `ExpressionVisitor` (Zero SQLi)

When translating LINQ `Expression` trees into SQL `WHERE` clauses:

- Allowlist every table/column identifier against a known `IReadOnlySet<string>`.
- Emit **every** constant and captured closure value as a numbered parameter
  (`@p0`, `@p1`, ...); never interpolate `node.Value` into SQL strings.
- Evaluate captured closures safely with `Compile(preferInterpretation: true)`
  to avoid unnecessary JIT emit overhead and AOT issues.
- Reject unsupported `ExpressionType` values loudly with `NotSupportedException`.

## WASM Source-Generated JS Interop

On `.NET 8/9/10` browser targets, prefer `[JSImport]` and `[JSExport]` on
`internal static partial` methods (`[SupportedOSPlatform("browser")]`) over
reflection-based JS marshaling for trimming and AOT predictability.
