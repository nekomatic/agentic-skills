# `TUnit` Data-Driven Tests, Parallel Control, and Native AOT

Provenance: Original `.NET 8/9/10` synthesis of `TUnit` source-generated data attributes and parallel execution controls.

## 1. `[Arguments]` (Including the `decimal` Attribute Trap)

C# attribute constructors do not accept `decimal` literals (`1.5m` fails with `CS0182`). Pass `string` or `double` literals (supported by modern `TUnit` conversion) or switch to `[MethodDataSource]`.

```csharp
using TUnit.Assertions;
using TUnit.Core;

public sealed class TaxTests
{
    [Test]
    [Arguments(100, "0.08", "108.00")]
    [Arguments(250, "0.10", "275.00")]
    public async Task CalculateGross_ReturnsExpectedAmount(
        int net,
        string rateText,
        string expectedText)
    {
        var rate = decimal.Parse(rateText, System.Globalization.CultureInfo.InvariantCulture);
        var expected = decimal.Parse(expectedText, System.Globalization.CultureInfo.InvariantCulture);

        var actual = Math.Round(net * (1m + rate), 2);
        await Assert.That(actual).IsEqualTo(expected);
    }
}
```

## 2. `[MethodDataSource]` and `[ClassDataSource]`

For rich domain records or shared expensive fixtures (containers, compiled schemas), use compile-time validated `[MethodDataSource]` or `[ClassDataSource<T>(Shared = SharedType.PerTestSession)]`.

```csharp
using TUnit.Core;

public sealed class DiscountMatrixTests
{
    public static IEnumerable<(decimal Subtotal, int Tier, decimal Expected)> Cases()
    {
        yield return (100m, 1, 95m);
        yield return (100m, 2, 90m);
        yield return (200m, 3, 170m);
    }

    [Test]
    [MethodDataSource(nameof(Cases))]
    public async Task ApplyTierDiscount_MatchesTable(decimal subtotal, int tier, decimal expected)
    {
        var actual = tier switch
        {
            1 => subtotal * 0.95m,
            2 => subtotal * 0.90m,
            _ => subtotal * 0.85m
        };

        await Assert.That(actual).IsEqualTo(expected);
    }
}
```

## 3. Controlling Parallelism (`[NotInParallel]`)

`TUnit` executes tests **in parallel by default**. Tag only tests that mutate shared process-global state (environment variables, `CultureInfo`, static caches) with `[NotInParallel("key")]`.

```csharp
[Test]
[NotInParallel("CurrentCulture")]
public async Task FormatsWithExplicitCulture()
{
    // Safe from racing other tests tagged with "CurrentCulture".
    await Assert.That(1234.5m.ToString("N1", System.Globalization.CultureInfo.InvariantCulture))
        .IsEqualTo("1,234.5");
}
```

## 4. Native AOT Test Execution

Because `TUnit` discovers tests via source generation instead of reflection, test binaries publish cleanly with `<PublishAot>true</PublishAot>` when all test helpers and serializers stay trim/AOT-safe (`JsonSerializerContext`, no `Activator.CreateInstance` on unannotated types).

## Checklist

- [+] Prefer `[MethodDataSource]` for `decimal`, `DateTimeOffset`, and complex domain records.
- [+] Use `[NotInParallel("group")]` narrowly instead of disabling parallelism globally.
- [+] Verify `<PublishAot>true</PublishAot>` compatibility if shipping AOT-targeted libraries.
- [-] Never pass `1.5m` directly into `[Arguments(...)]` (triggers `CS0182`).
