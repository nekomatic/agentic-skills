// MIT License - Original .NET 10 TUnit async assertion + FakeTimeProvider example
using Microsoft.Extensions.Time.Testing;

namespace Contoso.Testing.Integration;

internal sealed class DiscountPolicy(TimeProvider timeProvider)
{
    public decimal CalculateDiscount(decimal subtotal, DateTimeOffset expiresAt) =>
        timeProvider.GetUtcNow() <= expiresAt ? subtotal * 0.10m : 0m;
}

public sealed class OrderPricingTests
{
    [ClassDataSource<PostgresFixture>(Shared = SharedType.PerTestSession)]
    public required PostgresFixture Postgres { get; init; }

    [Test]
    public async Task Discount_Applies_Before_Expiry_And_Expires_Deterministically()
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero));
        var policy = new DiscountPolicy(clock);
        var expiresAt = clock.GetUtcNow().AddMinutes(10);

        var activeDiscount = policy.CalculateDiscount(100m, expiresAt);
        await Assert.That(activeDiscount).IsEqualTo(10m);

        clock.Advance(TimeSpan.FromMinutes(11));
        var expiredDiscount = policy.CalculateDiscount(100m, expiresAt);
        await Assert.That(expiredDiscount).IsEqualTo(0m);
        await Assert.That(Postgres.ConnectionString).IsNotEmpty();
    }
}
