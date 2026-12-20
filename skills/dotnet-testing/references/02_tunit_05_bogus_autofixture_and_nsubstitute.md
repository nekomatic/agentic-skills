# `Bogus`, `AutoFixture`, and `NSubstitute` Patterns

Provenance: Original `.NET 8/9/10` test-data and boundary-stubbing patterns.

## 1. Deterministic `Bogus` Fake Data Builder

Always set an explicit seed (`UseSeed(42)` or `Randomizer.Seed`) so any failing test reproduces identically across developer laptops and CI agents.

```csharp
using Bogus;

internal sealed record CustomerDraft(string Email, string FullName, string CountryCode);

internal static class CustomerFaker
{
    public static Faker<CustomerDraft> Create(int seed = 1337) =>
        new Faker<CustomerDraft>()
            .UseSeed(seed)
            .CustomInstantiator(f => new CustomerDraft(
                Email: f.Internet.Email(),
                FullName: f.Name.FullName(),
                CountryCode: f.Address.CountryCode()));
}
```

## 2. `AutoFixture` for Unrelated Valid Inputs

Use `AutoFixture` strictly to fill boilerplate properties that the test does not care about, while explicitly passing the domain values under test (avoid hiding meaningful test inputs inside anonymous generation).

```csharp
using AutoFixture;

var fixture = new Fixture();
var unrelatedSku = fixture.Create<string>();
var order = new OrderLine(sku: unrelatedSku, quantity: 3, unitPrice: 12.50m);
```

## 3. `NSubstitute` at True External Boundaries

Use `NSubstitute` for IO seams (payment gateways, email senders, external HTTP abstractions), never for pure domain logic or EF Core `DbSet<T>`.

```csharp
using NSubstitute;

public sealed class CheckoutServiceTests
{
    [Test]
    public async Task Submit_ValidOrder_ChargesGatewayOnce()
    {
        var gateway = Substitute.For<IPaymentGateway>();
        gateway.ChargeAsync(Arg.Any<decimal>(), Arg.Any<CancellationToken>())
            .Returns(new PaymentReceipt("rcpt_123"));

        var sut = new CheckoutService(gateway);
        var receipt = await sut.SubmitAsync(total: 99m, CancellationToken.None);

        await Assert.That(receipt.Id).IsEqualTo("rcpt_123");
        await gateway.Received(1).ChargeAsync(99m, Arg.Any<CancellationToken>());
    }
}
```

## Checklist

- [+] Pin `.UseSeed(...)` on every `Bogus` `Faker<T>` used in CI tests.
- [+] Assert exact arguments (`ChargeAsync(99m,...)`) instead of loose `Arg.Any<decimal>` everywhere.
- [+] Prefer real objects for entities, value objects, and validators.
- [-] Never mock `HttpClient` internals or `DbContext` when `StubHttp` / Testcontainers apply.
