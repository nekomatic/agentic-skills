using System.Collections.Concurrent;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Options;

namespace SecurityExamples.JwtDpopBff;

internal sealed record CachedTokenSet
{
    public required string AccessToken { get; init; }
    public required string RefreshToken { get; init; }
    public required DateTimeOffset ExpiresAtUtc { get; init; }
}

internal interface IServerSideTokenStore
{
    Task<string?> GetValidAccessTokenAsync(ClaimsPrincipal user, CancellationToken ct);
}

internal sealed class ServerSideTokenStore(
    IDistributedCache cache,
    TimeProvider timeProvider) : IServerSideTokenStore
{
    private static readonly TimeSpan RefreshSkew = TimeSpan.FromMinutes(1);
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _locks = new(StringComparer.Ordinal);

    public async Task<string?> GetValidAccessTokenAsync(ClaimsPrincipal user, CancellationToken ct)
    {
        var subject = user.FindFirst("sub")?.Value;
        if (string.IsNullOrEmpty(subject))
        {
            return null;
        }

        var cacheKey = $"bff-tokens:{subject}";
        var existing = await LoadAsync(cacheKey, ct);
        if (existing is null)
        {
            return null;
        }

        var now = timeProvider.GetUtcNow();
        if (existing.ExpiresAtUtc - RefreshSkew > now)
        {
            return existing.AccessToken;
        }

        // Single-flight per-user lock avoids concurrent rolling-refresh races.
        var gate = _locks.GetOrAdd(subject, static _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);
        try
        {
            var rechecked = await LoadAsync(cacheKey, ct);
            if (rechecked is null)
            {
                return null;
            }

            if (rechecked.ExpiresAtUtc - RefreshSkew > timeProvider.GetUtcNow())
            {
                return rechecked.AccessToken;
            }

            // Replace with real backchannel OAuth refresh exchange over HTTPS/private_key_jwt.
            return null;
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<CachedTokenSet?> LoadAsync(string key, CancellationToken ct)
    {
        var raw = await cache.GetStringAsync(key, ct);
        return string.IsNullOrEmpty(raw)
            ? null
            : JsonSerializer.Deserialize<CachedTokenSet>(raw);
    }
}

internal sealed class RejectUnknownAuthHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync() =>
        Task.FromResult(AuthenticateResult.Fail("Unknown or invalid token issuer."));
}
