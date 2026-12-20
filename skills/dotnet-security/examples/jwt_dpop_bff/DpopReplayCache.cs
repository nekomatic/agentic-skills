using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Caching.Distributed;

namespace SecurityExamples.JwtDpopBff;

internal interface IDpopReplayCache
{
    Task<bool> TryRecordProofAsync(string jti, DateTimeOffset expiresAtUtc, CancellationToken ct);
}

internal sealed class RedisDpopReplayCache(IDistributedCache cache) : IDpopReplayCache
{
    private const string Prefix = "dpop-jti:";

    public async Task<bool> TryRecordProofAsync(string jti, DateTimeOffset expiresAtUtc, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(jti))
        {
            return false;
        }

        var key = $"{Prefix}{jti}";
        var existing = await cache.GetStringAsync(key, ct);
        if (existing is not null)
        {
            return false;
        }

        await cache.SetStringAsync(
            key,
            "1",
            new DistributedCacheEntryOptions { AbsoluteExpiration = expiresAtUtc },
            ct);
        return true;
    }

    public static bool MatchesJktConfirmation(string? cnfClaimJson, ReadOnlySpan<byte> computedJktUtf8)
    {
        if (string.IsNullOrEmpty(cnfClaimJson))
        {
            return false;
        }

        using var doc = JsonDocument.Parse(cnfClaimJson);
        if (!doc.RootElement.TryGetProperty("jkt", out var jktProp))
        {
            return false;
        }

        var expected = jktProp.GetString();
        if (string.IsNullOrEmpty(expected))
        {
            return false;
        }

        var expectedBytes = Encoding.UTF8.GetBytes(expected);
        return expectedBytes.Length == computedJktUtf8.Length &&
               CryptographicOperations.FixedTimeEquals(expectedBytes, computedJktUtf8);
    }
}
