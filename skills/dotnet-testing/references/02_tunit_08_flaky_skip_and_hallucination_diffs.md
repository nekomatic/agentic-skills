# Flaky Tests, Skips, and Hallucinated Assertion Diffs

Provenance: Original `.NET 8/9/10` review diffs catching common test-suite shortcuts and LLM API hallucinations.

## 1. Silent Skips and Reward-Hacking Shortcuts

### Bad (Masks Regressions to Force Green CI)

```csharp
[Test]
[Skip("Flaky on CI, fix later")]
public async Task Refund_ExceedsBalance_Fails()
{
    // ...
}
```

### Good (Quarantine Only with Tracked Issue or Fix Root Cause)

Fix shared-state races with `[NotInParallel("group")]`, inject `FakeTimeProvider` instead of `DateTime.UtcNow`, or replace hardcoded ports with random Testcontainers host ports.

## 2. `Task.Delay` Timing Races vs `FakeTimeProvider`

### Bad (Slow and Flaky Under Loaded Agents)

```csharp
await Task.Delay(TimeSpan.FromSeconds(2));
await Assert.That(token.IsExpired).IsTrue();
```

### Good (Instant and Deterministic)

```csharp
fakeTimeProvider.Advance(TimeSpan.FromSeconds(2));
await Assert.That(token.IsExpired).IsTrue();
```

## 3. Sync-Over-Async Inside Test Methods

### Bad (Deadlock / Thread-Pool Starvation Risk)

```csharp
var result = service.ProcessAsync(ct).Result;
```

### Good (`async Task` All the Way Down)

```csharp
var result = await service.ProcessAsync(ct);
```

## 4. Common Hallucinated Assertion APIs (`TUnit` / `AwesomeAssertions`)

LLMs frequently mix syntax between `xUnit`, `NUnit`, `FluentAssertions`, and `TUnit`. Verify against the table below:

| Hallucinated / Wrong Call | Valid `.NET 8/9/10` Replacement | Library |
| --- | --- | --- |
| `Assert.That(x).Equals(y)` (calls `object.Equals`!) | `await Assert.That(x).IsEqualTo(y);` | `TUnit.Assertions` |
| `Assert.That(x).IsEqualTo(y)` (missing `await`!) | `await Assert.That(x).IsEqualTo(y);` | `TUnit.Assertions` |
| `x.Should.BeEqualTo(y)` | `x.Should.Be(y)` or `BeEquivalentTo(y)` | `AwesomeAssertions` |
| `using FluentAssertions;` (on Apache-2.0 package) | `using AwesomeAssertions;` | `AwesomeAssertions` |
| `Assert.ThrowsAsync<T>(async =>...)` in TUnit | `await Assert.That(async =>...).Throws<T>;` | `TUnit.Assertions` |

## Checklist

- [+] Fail PR hygiene checks on new untracked `[Skip]` / `[Fact(Skip=...)]` attributes.
- [+] Confirm every `TUnit` `Assert.That(...)` call is `await`ed.
- [+] Audit `using AwesomeAssertions;` vs commercial `FluentAssertions` v8+.
- [-] Never use `Thread.Sleep` or `Task.Delay` to wait for asynchronous assertions.
