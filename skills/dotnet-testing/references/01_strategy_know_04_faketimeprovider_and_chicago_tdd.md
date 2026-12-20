# 04. FakeTimeProvider & Classical (Chicago) TDD (.NET 8--10)

## Decision Table

| Concern | Recommended (Chicago / Detroit) | Avoid |
| --- | --- | --- |
| Domain collaborators | Construct **real** in-process objects (`new PricingService(new TierDiscountPolicy)`) (Best Practice) | Mocking every internal helper/policy with `NSubstitute`/`Moq` (Anti-Pattern) |
| What to assert | Final return value, state change, HTTP status/JSON, or DB row | Internal helper call counts or private execution order |
| Time / expiry / retry | Inject `TimeProvider`; test with `FakeTimeProvider.Advance(...)` (Best Practice) | `DateTime.UtcNow` + `await Task.Delay(...)` (Anti-Pattern) |
| Outbound HTTP unit tests | Stub at `HttpMessageHandler.SendAsync` (Best Practice) | Mocking non-virtual `HttpClient` methods (Anti-Pattern) |

## Deterministic Time Testing

Package: `Microsoft.Extensions.TimeProvider.Testing` (MIT). Runs expiry, lockout,
sliding-window, and `Retry-After` tests in microseconds with zero flakes.

```csharp
using Microsoft.Extensions.Time.Testing;

[Fact]
public void TokenCache_Expires_AfterTtl()
{
    var clock = new FakeTimeProvider(new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero));
    var cache = new SlidingTokenCache(clock, TimeSpan.FromMinutes(5));
    cache.Set("tok-1");

    clock.Advance(TimeSpan.FromMinutes(4));
    Assert.True(cache.TryGet(out _));

    clock.Advance(TimeSpan.FromMinutes(2));
    Assert.False(cache.TryGet(out _));
}
```

## Stubbing `HttpMessageHandler` Cleanly

Intercept HTTP calls at the handler boundary so URI construction, HTTP verb,
`Authorization` header, and response deserialization execute for real:

```csharp
internal sealed class StubHttpHandler(
    Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond)
    : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken ct) => respond(request, ct);
}
```

## Classical (Chicago) State-Based Domain Test

Tests survive internal refactors (renaming/splitting helper methods) because
assertions target observable outcomes, not mocked call graphs:

```csharp
[Fact]
public void ApplyDiscount_GoldMember_ReturnsExpectedTotal()
{
    var service = new PricingService(new TierDiscountPolicy(), new TaxCalculator());
    var order = new Order([new LineItem(Sku: "BK-1", UnitPrice: 100m, Quantity: 2)]);

    OrderSummary summary = service.Price(order, CustomerTier.Gold);

    Assert.Equal(160m, summary.SubtotalAfterDiscount);
    Assert.Equal(CustomerTier.Gold, summary.AppliedTier);
}
```

## Conflict Boundary Reminder

Never blend `Chicago` ("real collaborators, assert state") and `London` ("mock
collaborators, assert interactions") rules inside the same unit-test project
. See `05-london-bdd-pbt-mutation-and-archunit.md` for opt-in
isolated boundary suites.

## Bad -> Good Diff: Flaky Sleep Test

```diff
- cache.Set("tok-1", ttl: TimeSpan.FromSeconds(2));
- await Task.Delay(TimeSpan.FromSeconds(3));
- Assert.False(cache.TryGet(out _));
+ var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
+ var cache = new SlidingTokenCache(clock, TimeSpan.FromMinutes(5));
+ cache.Set("tok-1");
+ clock.Advance(TimeSpan.FromMinutes(6));
+ Assert.False(cache.TryGet(out _));
```

## Verification Checklist

- [ ] Production code injects `TimeProvider` (`TimeProvider.System` in DI).
- [ ] Zero `Task.Delay` or ambient `DateTime.UtcNow` calls in unit tests.
- [ ] Pure domain tests use real collaborators and assert final state/output.
- [ ] Only slow, external, or non-deterministic I/O boundaries are stubbed.

## Modern Test Runner & Assertion Choices (`.NET 8 / 9 / 10`)

- **`TUnit`** (MIT, source-generated): Fast parallel test execution,
 compile-time `[Test]` / `[Arguments]` discovery, and Native AOT test runs --
 strong alternative to xUnit v3 for new suites.
- **`AwesomeAssertions`** (Apache-2.0): Drop-in open-source fork of
 FluentAssertions v7 avoiding **FluentAssertions v8+** commercial licensing.
 `Shouldly` (BSD-2-Clause) is another OSS option for readable assertions.
- Pair `FakeTimeProvider` + `TUnit` + `AwesomeAssertions` (or `Assert.*`) with
 deterministic `Bogus` seeds (`Randomizer.Seed = new Random(42)`) so failed
 runs replay identically.
