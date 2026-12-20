# C# 12--14 Language Baseline & Solution Hygiene (.NET 8--10)

## Contents

- [1. Target Framework & Feature Matrix](#1-target-framework--feature-matrix)
- [2. C# 14 `field` Keyword & `extension(...)` Member Blocks](#2-c-14-field-keyword--extension-member-blocks)
- [3. Primary Constructors (`CS9124`), Collections & `params ReadOnlySpan<T>`](#3-primary-constructors-cs9124-collections--params-readonlyspant)
- [4. `System.Threading.Lock` (.NET 9+)](#4-systemthreadinglock-net-9)
- [5. Solution Hygiene: `.slnx`, CPM & Supply Chain](#5-solution-hygiene-slnx-cpm--supply-chain)
- [6. `.NET 10` File-Based Apps (`dotnet run app.cs`)](#6-net-10-file-based-apps-dotnet-run-appcs)
- [7. Strict Nullable, `PolySharp`, NuGet OIDC & `<NoWarn>` Caps](#7-strict-nullable-polysharp-nuget-oidc--nowarn-caps)
- [8. Hardening Diffs & Checklist](#8-hardening-diffs--checklist)

## 1. Target Framework & Feature Matrix

Target `.NET 8`, `.NET 9`, and `.NET 10` (`C# 12--14`) exclusively. Reject
post-`.NET 10` preview TFMs and `C# 15` syntax.

| Feature / Tooling | Minimum Version | Key Value |
| --- | --- | --- |
| Primary constructors, collection expressions (`[...]`) | `.NET 8` / `C# 12` | Concise DI wiring and unified collection literals |
| `params ReadOnlySpan<T>` | `.NET 9` / `C# 13` | Zero-heap-alloc variadic helpers |
| `System.Threading.Lock` | `.NET 9` | Dedicated `EnterScope` critical section |
| `.slnx` XML solution format | `.NET 9.0.200+` SDK | GUID-free, merge-friendly solution diffs |
| `field` keyword, `extension(...)` blocks | `.NET 10` / `C# 14` | Eliminate trivial backing fields; group extension properties/operators |
| File-based apps (`dotnet run app.cs`) | `.NET 10` SDK | Single-file utilities with `#:package` / `#:property` |

## 2. C# 14 `field` Keyword & `extension(...)` Member Blocks

The `field` contextual keyword references the compiler-synthesized backing field
inside property accessors so you do not need manual `_slug` fields for guarded
properties.

```csharp
internal sealed class TenantProfile
{
    public string Slug
    {
        get;
        init
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(value);
            field = value.Trim().ToLowerInvariant();
        }
    } = string.Empty;
}

internal sealed class RetryConfig
{
    public int MaxAttempts
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 10);
            field = value;
        }
    } = 3;
}
```

Edge case: if a type already declares a member named `field`, disambiguate with
`@field` or `this.field`. Put multi-field invariants or non-trivial domain
parsing into value objects (`Vogen` or `readonly record struct`) instead of
scattering mutable setters across DTOs.

C# 14 `extension(Type receiver)` blocks inside `static class` types group
extension methods, properties, operators, and static extension members cleanly:

```csharp
internal static class MoneyExtensions
{
    extension(decimal amount)
    {
        public bool IsPositive => amount > 0m;

        public decimal ApplyTax(decimal rate) =>
            Math.Round(amount * (1m + rate), 2, MidpointRounding.AwayFromZero);
    }

    extension(ReadOnlySpan<char> source)
    {
        public bool IsBlank => source.Trim().IsEmpty;
    }

    extension(string)
    {
        public static string DefaultCurrency => "USD";
    }
}
```

Keep extension blocks cohesive and domain-scoped. Never emulate global mutable
state or hidden I/O inside extension properties.

## 3. Primary Constructors (`CS9124`), Collections & `params ReadOnlySpan<T>`

Use primary constructors for slim DI services and handlers. **Never** assign a
primary-constructor parameter to an explicit field AND also reference the
parameter inside methods (`CS9124` creates two diverging storage slots).

Use collection expressions (`[]`, `[a, b]`, `[.. left, .. right]`) uniformly
across arrays, spans, `ImmutableArray<T>`, and read-only interfaces. Note that
passing `[...]` to `List<T>` still allocates a mutable list.

Declare `params ReadOnlySpan<T>` on `.NET 9+` hot-path helpers so callers pass
variable arguments without allocating a temporary `T[]`:

```csharp
internal static class SpanMath
{
    internal static int SumPositive(params ReadOnlySpan<int> values)
    {
        int sum = 0;
        foreach (int value in values)
        {
            if (value > 0)
            {
                sum += value;
            }
        }

        return sum;
    }
}
```

## 4. `System.Threading.Lock` (.NET 9+)

Prefer `System.Threading.Lock` over `private readonly object _gate = new();`.
Store the field explicitly as `Lock` -- typing it as `object` or `var` typed as
`object` bypasses the specialized `EnterScope` lowering and falls back to
legacy `Monitor`. Never lock on `this`, `typeof(T)`, or strings, and never hold
a `Lock` across `await`.

```csharp
internal sealed class BoundedCounter
{
    private readonly Lock _gate = new();
    private int _value;

    public int Increment(int max)
    {
        lock (_gate)
        {
            if (_value < max)
            {
                _value++;
            }

            return _value;
        }
    }
}
```

## 5. Solution Hygiene: `.slnx`, CPM & Supply Chain

### `.slnx` Migration

Migrate legacy `.sln` files with `dotnet solution migrate MyApp.sln` (requires
`.NET 9.0.200+` or `.NET 10` SDK). Pin the SDK in `global.json`, verify CI YAML
and `Dockerfile` paths, and keep only one canonical solution file after cutover
to avoid drift.

```xml
<Solution>
  <Folder Name="/src/">
    <Project Path="src/Orders.Domain/Orders.Domain.csproj" />
    <Project Path="src/Orders.Api/Orders.Api.csproj" />
  </Folder>
  <Folder Name="/tests/">
    <Project Path="tests/Orders.Tests/Orders.Tests.csproj" />
  </Folder>
  <Folder Name="/Solution Items/">
    <File Path="Directory.Build.props" />
    <File Path="Directory.Packages.props" />
    <File Path="global.json" />
  </Folder>
</Solution>
```

### Central Package Management (CPM)

Enable CPM once at the repository root in `Directory.Packages.props` and strip
inline `Version="..."` attributes from individual `.csproj` files (otherwise
MSBuild fails with `NU1008`):

```xml
<Project>
  <PropertyGroup>
    <ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>
    <CentralPackageTransitivePinningEnabled>true</CentralPackageTransitivePinningEnabled>
  </PropertyGroup>
  <ItemGroup>
    <PackageVersion Include="Microsoft.Extensions.Hosting" Version="10.0.0" />
    <PackageVersion Include="Meziantou.Analyzer" Version="2.0.180" />
  </ItemGroup>
</Project>
```

Commit `packages.lock.json` (`<RestorePackagesWithLockFile>true</RestorePackagesWithLockFile>`)
for production apps, restore in CI with `--locked-mode`, and configure
`packageSourceMapping` in `nuget.config` when mixing private and public feeds.
Avoid `VersionOverride` except temporarily with an explicit tracking ticket.

## 6. `.NET 10` File-Based Apps (`dotnet run app.cs`)

Single-file `.cs` utilities run directly via `dotnet run tool.cs -- --flag val`
without a `.csproj`. Supported directives:

| Directive | Purpose |
| --- | --- |
| `#:package Name@Version` | Reference a pinned NuGet package (never `*`) |
| `#:property Key=Value` | Set MSBuild property (`TargetFramework`, `Nullable`, `PublishAot`) |
| `#:sdk Microsoft.NET.Sdk.Web` | Switch SDK for small web probes |
| `#:project ./src/Lib/Lib.csproj` | Reference an existing project |
| `#:include helpers.cs` | Include sibling C# helper (`.NET 10.0.300+` SDK) |

Two common traps:
1. **Parent MSBuild inheritance**: A `.cs` script placed inside a repo inherits
   parent `Directory.Build.props` and `Directory.Packages.props`. Keep scratch
   probes outside strict repo roots.
2. **Default AOT mode**: File-based apps default to `PublishAot=true`. Use
   `JsonSerializerContext` and `[GeneratedRegex]` instead of disabling AOT.
3. **Supply chain**: Never run untrusted `.cs` scripts outside an isolated
   container because `#:package` and MSBuild evaluation execute code at restore.

Graduate prototypes cleanly via `dotnet project convert app.cs`.

## 7. Strict Nullable, `PolySharp`, NuGet OIDC & `<NoWarn>` Caps

- **Strict nullable in CI**:
  ```xml
  <PropertyGroup>
    <Nullable>enable</Nullable>
    <WarningsAsErrors Condition="'$(CI)' == 'true'">$(WarningsAsErrors);nullable</WarningsAsErrors>
  </PropertyGroup>
  ```
- **`PolySharp` for `netstandard2.0` libraries/analyzers**: Add `PolySharp` with
  `PrivateAssets="all"` to emit `internal` compiler attributes
  (`[SetsRequiredMembers]`, `IsExternalInit`, `[DynamicallyAccessedMembers]`,
  `CallerArgumentExpression`) with zero runtime dependencies.
- **NuGet Trusted Publishing (OIDC)**: Replace long-lived `NUGET_API_KEY` secrets
  with short-lived OIDC tokens scoped to exact repo/workflow/environment. Enable
  SourceLink (`PublishRepositoryUrl`, `EmbedUntrackedSources`) and deterministic
  builds (`ContinuousIntegrationBuild`).
- **`<NoWarn>` cap**: Keep `<NoWarn>` empty or strictly documented per project
  with an expiration ticket. Never silence `CS86*`, `CS9124`, `CA53*`, `IL2026`,
  `IL3050`, or `VSTHRD002` repo-wide.

## 8. Hardening Diffs & Checklist

### Primary-Constructor Double Capture (`CS9124`)

```diff
- internal sealed class Session(string tenantId)
- {
-     public string TenantId { get; } = tenantId;
-     public string Format(string user) => $"{tenantId}:{user}";
- }
+ internal sealed class Session(string tenantId)
+ {
+     public string TenantId { get; } = tenantId;
+     public string Format(string user) => $"{TenantId}:{user}";
+ }
```

### Mutable `List<T>` Inside `record` Breaks Value Equality

```diff
- internal sealed record Cart(string Id, List<string> Items);
+ internal sealed record Cart(string Id, ImmutableArray<string> Items);
```

*(Note: `ImmutableArray<T>` still compares by reference in synthesized record
`Equals` unless you override `Equals`/`GetHashCode` with `SequenceEqual` or
wrap in an `EquatableArray<T>` struct. It prevents aliasing on `with` copies.)*

### Checklist

- [ ] Target TFM is `net8.0`, `net9.0`, or `net10.0` (`C# 12--14`) only.
- [ ] `field` replaces trivial private backing fields; `Lock` is typed as `System.Threading.Lock`.
- [ ] Zero `CS9124` double-captures and zero mutable collections inside `record` DTOs.
- [ ] Single `.slnx` solution file, CPM enabled with `CentralPackageTransitivePinningEnabled`, lockfile committed.
- [ ] Zero un-justified `<NoWarn>`, `#pragma warning disable`, or `null!`/`!.` suppressions.
