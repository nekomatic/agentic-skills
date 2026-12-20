# 03. Modern C# 12--14 Idioms & Pitfalls (.NET 8--10)

Original `.NET 8 / 9 / 10` (`C# 12 / 13 / 14`) guidance covering high-value
language features and their subtle runtime/compiler traps. Strictly excludes
`C# 15` / post-.NET 10 preview syntax.

## 1. C# 14 `field`-Backed Property Guards

Replace boilerplate private backing fields when validating or normalizing
property assignments -- closes the EF Core materialization bypass cleanly:

```csharp
internal sealed class Customer
{
    public string Email
    {
        get => field;
        init
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(value);
            field = value.Trim().ToLowerInvariant();
        }
    } = string.Empty;
}
```

*Note*: Ensure `field` does not collide with an existing member named `field`
(escape with `@field` if migrating legacy types).

## 2. C# 14 Extension Members (`extension(...)`)

C# 14 introduces `extension` blocks supporting extension **properties** and
**static** extension members alongside methods:

```csharp
public static class SpanExtensions
{
    extension(ReadOnlySpan<byte> span)
    {
        public bool IsEmptyOrWhitespace => span.Trim((byte)' ').IsEmpty;
    }

    extension<T>(IReadOnlyList<T>)
    {
        public static IReadOnlyList<T> Empty => [];
    }
}
```

Keep extension blocks cohesive and narrow; avoid polluting global namespaces
with vague helper names.

## 3. `.NET 9 / 10` `System.Threading.Lock`

Prefer `System.Threading.Lock` over `lock (new object)`:

```csharp
private readonly Lock _gate = new();
private int _count;

public void Increment()
{
    using (_gate.EnterScope())
    {
        _count++;
    }
}
```

`Lock` avoids monitor-table overhead and emits clearer compiler diagnostics
if accidentally cast to `object` and locked with the legacy `Monitor` path.

## 4. Critical C# 12--14 Traps

| Trap | Failure Mode | Safe Fix |
| --- | --- | --- |
| Primary-ctor mutable capture (`CS9124`) | Assigning parameter directly AND referencing it in a method stores **two** copies (backing field + parameter!) | Assign once to a `readonly` field or validate directly into properties |
| `record` with `List<T>` / `Dictionary<K,V>` | Synthesized `Equals` compares collections by **reference identity**, and `with { }` shallow-copies aliasing mutable state | Use `ImmutableArray<T>` or `EquatableArray<T>` (and custom `Equals` if array semantics matter) |
| Non-exhaustive `enum` `switch` | Compiler does not reject `(OrderState)99`, throwing `SwitchExpressionException` at runtime | Handle invalid cast values explicitly with `_ => throw new UnreachableException(...)` or `ArgumentOutOfRangeException` |
| `params ReadOnlySpan<T>` (`C# 13+`) | Mutating or escaping stack-allocated span across `await` fails compile or causes invalid lifetime | Keep `ReadOnlySpan<T>` strictly synchronous; materialize if crossing `await` |

```csharp
// BAD (CS9124): parameter 'rate' captured into hidden field AND copied to mutable property
internal sealed class PricingBad(decimal rate)
{
    public decimal Rate { get; set; } = rate;
    public decimal Compute(decimal amount) => amount * rate; // Reads stale param!
}

// GOOD: immutable single source of truth (zero CS9124, zero accidental mutation)
internal sealed class PricingGood(decimal rate)
{
    public decimal Rate { get; init; } = rate;
    public decimal Compute(decimal amount) => amount * Rate;
}
```

## Verification Checklist

- `[ ]` `CS9124` warnings are treated as errors in CI (`TreatWarningsAsErrors`).
- `[ ]` `sealed` is default on records and non-extensible service classes.
- `[ ]` Records never store mutable `List<T>` / `Dictionary<K,V>` properties.
- `[ ]` `.NET 9/10` synchronization uses `System.Threading.Lock`, not `object`.
- `[ ]` Zero `C# 15` (`union` / `closed`) preview syntax appears in `<= .NET 10` projects.
