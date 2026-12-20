# Modern C# 12-14, `.slnx`, CPM & File-Based Apps (.NET 8-10)

Original MIT guidance covering `C# 12-14` / `.NET 8-10` idioms and solution hygiene (zero verbatim text from CC-BY-SA or unlicensed repos).

## C# 12-14 High-Signal Idioms

- **`field` contextual keyword (C# 14)**: Validate `init`/setter invariants cleanly without manual backing fields; default to `internal sealed` and `init` immutability.
- **Extension members (C# 14)**: Group extension properties and static helpers in `extension(T)` blocks where cohesive.
- **`System.Threading.Lock` (`.NET 9/10`)**: Prefer `Lock` over locking on `object` when mutable state genuinely requires synchronization.
- **Collection expressions & `params ReadOnlySpan<T>` (C# 12-13)**: Cut temporary `new[]` allocations on hot paths; avoid `null!`, `!.`, and exposed mutable collections.

```csharp
internal sealed class RatePolicy
{
    public int MaxPerMinute
    {
        get => field;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            field = value;
        }
    } = 60;

    public RatePolicy WithMaxPerMinute(int next) => new() { MaxPerMinute = next };
}
```

## Common Modern C# Traps

| Trap | Why It Fails | Safe Replacement |
| --- | --- | --- |
| Primary constructor parameter captured in method & also assigned (`CS9124`) | Creates silent duplicate storage or stale captured value | Copy to explicit `private readonly` field or use explicit constructor |
| `record Order(Guid Id, List<Item> Items)` | `List<T>` uses reference equality; `record` equality and `with` shallow copy break | Use `ImmutableArray<Item>` or custom `Equals`/`GetHashCode` |
| Locking on `object` or `this` | External callers can deadlock against `this`; misses `.NET 9/10` `Lock` fast path | `private readonly Lock _gate = new;` |
| Post-.NET 10 preview syntax in production apps | Breaks LTS/stable toolchains and team builds | Stay strictly on `C# 12-14` / `.NET 8-10` |

## `.slnx` Solutions & Central Package Management (CPM)

Migrate legacy GUID-heavy `.sln` files with `dotnet solution migrate`, and enforce one version source of truth via `Directory.Packages.props`:

```xml
<Project>
  <PropertyGroup>
    <ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>
    <CentralPackageTransitivePinningEnabled>true</CentralPackageTransitivePinningEnabled>
  </PropertyGroup>
  <ItemGroup>
    <PackageVersion Include="xunit.v3" Version="2.0.0" />
    <PackageVersion Include="AwesomeAssertions" Version="8.0.0" />
  </ItemGroup>
</Project>
```

Keep individual `.csproj` `<PackageReference Include="..." />` elements free of inline `Version="..."` attributes.

## `.NET 10` File-Based Apps (`dotnet run app.cs`)

For small build/automation scripts replacing brittle shell glue, `.NET 10` runs single-file C# directly with `#:package`, `#:sdk`, and `#:property` directives:

```csharp
#:package System.Text.Json@10.0.0
#:property PublishAot=false

Console.WriteLine("Quick .NET 10 single-file tool ready.");
```
