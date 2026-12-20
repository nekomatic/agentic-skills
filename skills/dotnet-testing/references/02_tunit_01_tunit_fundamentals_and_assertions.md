# `TUnit` Fundamentals and Async Assertions

Provenance: Original `.NET 8/9/10` synthesis of `TUnit` on `Microsoft.Testing.Platform` (MIT community consensus: `kevintsengtw`, `glennawatson`, `managedcode`).

## 1. Minimal `TUnit` Project File (No `Microsoft .NET.Test.Sdk`)

`TUnit` builds on `Microsoft.Testing.Platform` (MTP) and discovers tests via a Roslyn source generator at compile time. Installing `Microsoft .NET.Test.Sdk` pulls in legacy VSTest hooks and causes host conflicts.

```xml
<Project Sdk="Microsoft .NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <IsTestProject>true</IsTestProject>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="TUnit" />
  </ItemGroup>
</Project>
```

Run with MTP flags under `.NET 10` (`dotnet test --project...` or `dotnet run -c Release`).

## 2. Basic `[Test]` and Fluent `Assert.That`

`TUnit` unifies unit and parameterized tests under `[Test]`, and assertions are awaited (`await Assert.That(...)`) so async checks, exception matching, and rich failure diffs compose cleanly without blocking threads.

```csharp
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

public sealed class PriceCalculatorTests
{
    [Test]
    public async Task ApplyDiscount_ValidRate_ReducesTotal()
    {
        var sut = new PriceCalculator();

        var total = sut.ApplyDiscount(subtotal: 200m, percentOff: 15);

        await Assert.That(total).IsEqualTo(170m);
    }

    [Test]
    public async Task ApplyDiscount_NegativeRate_ThrowsArgumentOutOfRange()
    {
        var sut = new PriceCalculator();

        await Assert.That(() => sut.ApplyDiscount(100m, -5))
            .Throws<ArgumentOutOfRangeException>();
    }
}
```

## 3. Lifecycle Hooks (`[Before]` / `[After]`)

Use `[Before(Test)]` / `[After(Test)]` for per-test isolation and `[Before(Class)]` / `[After(Class)]` (`static`) for shared read-only state.

```csharp
using TUnit.Core;

public sealed class WorkspaceFileTests
{
    private string _tempDir = string.Empty;

    [Before(Test)]
    public void CreateTempDirectory()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"tunit-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    [After(Test)]
    public void DeleteTempDirectory()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [Test]
    public async Task TempDirectory_ExistsDuringTest()
    {
        await Assert.That(Directory.Exists(_tempDir)).IsTrue();
    }
}
```

## Checklist

- [+] Omit `Microsoft .NET.Test.Sdk` from `TUnit` `.csproj` files.
- [+] Always `await` every `Assert.That(...)` expression (unawaited assertions silently skip failures).
- [+] Use `[Before(Test)]`/`[After(Test)]` for deterministic per-test cleanup.
- [-] Never use `async void` test methods; always return `Task`.
