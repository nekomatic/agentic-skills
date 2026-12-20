# Property-Based Testing with `FsCheck` and `CsCheck`

Provenance: Original `.NET 8/9/10` guidance for invariant verification, shrinking, and reproducible seeds.

## 1. When Property Testing Beats Example-Based Tests

Example-based unit tests verify 3-5 cases you remembered. Property-based tests generate hundreds of edge-case inputs (empty strings, boundary ints, Unicode surrogates, duplicate keys) and automatically **shrink** failures to the smallest counterexample.

Ideal targets:
- Round-trip serializers (`Decode(Encode(x)) == x`).
- Pure parsers and formatters (never throw unexpected exceptions on arbitrary strings).
- Money/quantity arithmetic (commutativity, conservation of totals across splits).
- Idempotent state transitions (`Apply(Apply(s, cmd)) == Apply(s, cmd)`).

## 2. `CsCheck` C#-Idiomatic Invariant Check

`CsCheck` offers fast, zero-dependency C# generators with deterministic replay seeds and built-in shrinking.

```csharp
using CsCheck;

public sealed class MoneySplitPropertyTests
{
    [Test]
    public void SplitEvenly_ConservesTotalCents()
    {
        Gen.Int[0, 10_000_000]
            .Select(Gen.Int[1, 25])
            .Sample((totalCents, parts) =>
            {
                var shares = SplitEvenly(totalCents, parts);
                return shares.Count == parts
                    && shares.Sum() == totalCents
                    && shares.Max() - shares.Min() <= 1;
            }, iter: 1_000);
    }

    private static List<int> SplitEvenly(int totalCents, int parts)
    {
        var baseShare = totalCents / parts;
        var remainder = totalCents % parts;
        return Enumerable.Range(0, parts)
            .Select(i => baseShare + (i < remainder ? 1 : 0))
            .ToList();
    }
}
```

## 3. Replaying a Shrunk Counterexample (`FsCheck` / `CsCheck`)

When CI reports a failure seed, turn the shrunk minimal input into a permanent regression `[Test]`/`[Arguments]` case alongside keeping the property test active.

```csharp
// Example: replay a CsCheck seed printed on failure:
// Gen.Int[0, 10_000_000].Sample(..., seed: "a1b2c3d4e5");
```

## Checklist

- [+] State algebraic invariants (round-trip, conservation, bounds, monotonicity), not reimplemented code.
- [+] Cap generated collection sizes (`[0, 100]`) so property runs stay fast in PR CI.
- [+] Promote every discovered shrunk counterexample into an explicit regression test.
- [-] Never run non-deterministic random tests without printing the replay seed on failure.
