# 02. BannedApiAnalyzers & PublicApiAnalyzers

Before writing a custom C# `DiagnosticAnalyzer` or maintaining manual API
review checklists, check whether plain-text Roslyn symbol files solve the
problem with zero C# maintenance.

## Comparison Table

| Tool | Rule IDs | Apply When | Avoid When |
| --- | --- | --- | --- |
| `Microsoft.CodeAnalysis.BannedApiAnalyzers` | `RS0030` (usage), `RS0031` (duplicate ban) | Blocking known unsafe, legacy, or AOT-hostile APIs org-wide | Rule needs dataflow or multi-statement semantic checks |
| `Microsoft.CodeAnalysis.PublicApiAnalyzers` | `RS0016` (undeclared), `RS0017` (removed), `RS0036`/`RS0037` (nullable mismatch) | Versioned NuGet packages and shared enterprise SDKs | Internal apps where all callers compile in one solution |

Both packages are MIT-licensed and maintained inside the official Roslyn
analyzers tooling. Add them with `PrivateAssets="all"` so they never leak to
downstream package consumers.

## Wiring `BannedApiAnalyzers` (`BannedSymbols.txt`)

Reference the package and include `BannedSymbols.txt` as `<AdditionalFiles>` in
root `Directory.Build.props`. If you omit `<AdditionalFiles>`, the file is
silently ignored!

```xml
<Project>
  <ItemGroup>
    <PackageReference Include="Microsoft.CodeAnalysis.BannedApiAnalyzers" Version="3.3.4" PrivateAssets="all" />
    <AdditionalFiles Include="$(MSBuildThisFileDirectory)BannedSymbols.txt" Visible="false" />
  </ItemGroup>
</Project>
```

### Doc-ID Prefix Cheat Sheet

Every line uses XML documentation ID format followed by an optional `;reason`
shown directly inside the compiler diagnostic message:

- `T:` -- Type (`T:System.Runtime.Serialization.Formatters.Binary.BinaryFormatter`)
- `M:` -- Method (`M:System.Threading.Tasks.Task.Wait(System.TimeSpan)`)
- `P:` -- Property (`P:System.DateTime.Now`)
- `F:` -- Field (`F:System.String.Empty`)
- `E:` -- Event (`E:System.AppDomain.UnhandledException`)
- Generic arity uses backticks: `` P:System.Threading.Tasks.Task`1.Result ``
- Constructors use `#ctor`: `M:MyType.#ctor(System.String)`

### High-Value Starter Bans

```text
# Time & Determinism
P:System.DateTime.Now;Use injected TimeProvider.GetUtcNow() instead.
P:System.DateTime.UtcNow;Inject TimeProvider for deterministic testing.

# Async & Threading
P:System.Threading.Tasks.Task`1.Result;Use await to prevent thread-pool starvation (VSTHRD002).
M:System.Threading.Tasks.Task.Wait;Use await to prevent deadlocks (VSTHRD002).
M:System.Threading.Thread.Sleep(System.Int32);Use Task.Delay with CancellationToken or TimeProvider.

# Security & Native AOT
T:System.Runtime.Serialization.Formatters.Binary.BinaryFormatter;Unsafe deserialization (RCE). Use System.Text.Json.
T:System.Security.Cryptography.MD5;Weak hash algorithm. Use SHA256 or SHA512.
T:System.Security.Cryptography.SHA1;Weak hash algorithm. Use SHA256 or SHA512.
M:System.Type.GetType(System.String);Breaks Native AOT trimming. Use static dispatch or source generation.
M:System.Activator.CreateInstance(System.Type);Breaks AOT and risks type injection. Use DI or factories.
```

You can layer **multiple** `BannedSymbols*.txt` files (for example an org-wide
file plus a stricter `BannedSymbols.Web.txt` for ASP.NET Core projects) because
the analyzer merges every `AdditionalFiles` item matching `BannedSymbols*.txt`.

## Wiring `PublicApiAnalyzers` (`PublicAPI.*.txt`)

Place two plain-text files beside each externally shipped library `.csproj`:

```xml
<ItemGroup>
  <PackageReference Include="Microsoft.CodeAnalysis.PublicApiAnalyzers" Version="3.3.4" PrivateAssets="all" />
  <AdditionalFiles Include="PublicAPI.Shipped.txt" />
  <AdditionalFiles Include="PublicAPI.Unshipped.txt" />
</ItemGroup>
```

- `PublicAPI.Shipped.txt`: Released public contract (immutable inside a major
  version).
- `PublicAPI.Unshipped.txt`: Public APIs added since the last release.

Prefix both files with `#nullable enable` so nullability annotations are tracked
as part of the binary and source contract (`RS0036`/`RS0037`).

```text
#nullable enable
MySdk.Contracts.OrderId
MySdk.Contracts.OrderId.Value.get -> string
MySdk.Client.OrderClient.GetOrderAsync(MySdk.Contracts.OrderId id, System.Threading.CancellationToken cancellationToken = default) -> System.Threading.Tasks.Task<MySdk.Contracts.OrderDto?>
```

### Release Cut Workflow

1. During feature development, accept the IDE quick fix to append new public
   members to `PublicAPI.Unshipped.txt`.
2. When reviewing a PR, inspect diffs in `PublicAPI.Unshipped.txt` and
   `PublicAPI.Shipped.txt` first -- accidental breaking changes jump out
   immediately.
3. On minor/major release cut, move all entries from `PublicAPI.Unshipped.txt`
   into `PublicAPI.Shipped.txt` (leaving `#nullable enable` intact in both).
4. Removed lines prefixed with `*REMOVED*` require a major-version bump and
   deprecation notice.

## Promoting Rules in `.editorconfig`

```ini
[*.cs]
# Ban forbidden APIs as CI errors once legacy call sites are cleared
dotnet_diagnostic.RS0030.severity = error
# Guard public SDK binary/source compatibility
dotnet_diagnostic.RS0016.severity = error
dotnet_diagnostic.RS0017.severity = error
dotnet_diagnostic.RS0037.severity = warning
```

## Common Traps

- Forgetting `Visible="false"` or `<AdditionalFiles>` for `BannedSymbols.txt`.
- Enabling `PublicApiAnalyzers` on internal deployable web apps (creates noisy
  merge conflicts without external binary consumers).
- Banning an overloaded method without parameter types, or forgetting backticks
  on generic arity.
