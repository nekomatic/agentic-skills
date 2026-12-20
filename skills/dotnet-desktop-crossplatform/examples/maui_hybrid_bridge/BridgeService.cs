using System.Security.Cryptography;
using System.Text;
using Microsoft.JSInterop;
using Microsoft.Maui.Storage;

namespace CrossPlatformDesktop.MauiHybrid;

internal sealed class BridgeService(HybridHostConfig config, ISecureStorage secureStorage) : IDisposable
{
    private const string SessionTokenKey = "hybrid.session_token";
    private bool _disposed;

    [JSInvokable]
    public async Task<BridgeOutcome<string>> DispatchAsync(
        BridgeCommandRequest request,
        CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ct.ThrowIfCancellationRequested();

        if (!config.AllowedBridgeCommands.Contains(request.Command))
        {
            return new BridgeOutcome<string>.Rejected("Command is not allowlisted.");
        }

        if (Encoding.UTF8.GetByteCount(request.RelativePath) > config.MaxBridgePayloadBytes)
        {
            return new BridgeOutcome<string>.Rejected("Payload exceeds size limit.");
        }

        return request.Command switch
        {
            "status.read" => await ReadAllowedAssetStatusAsync(request.RelativePath, ct).ConfigureAwait(false),
            "session.clear" => ClearSession(),
            _ => new BridgeOutcome<string>.Rejected("Unsupported command.")
        };
    }

    internal async Task SaveSessionTokenAsync(ReadOnlyMemory<byte> utf8Token, CancellationToken ct)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ct.ThrowIfCancellationRequested();

        if (utf8Token.IsEmpty)
        {
            throw new ArgumentException("Session token must not be empty.", nameof(utf8Token));
        }

        byte[] copy = utf8Token.ToArray();
        try
        {
            string encoded = Convert.ToBase64String(copy);
            await secureStorage.SetAsync(SessionTokenKey, encoded).ConfigureAwait(false);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(copy);
        }
    }

    private Task<BridgeOutcome<string>> ReadAllowedAssetStatusAsync(string relativePath, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(relativePath) || Path.IsPathRooted(relativePath))
        {
            return Task.FromResult<BridgeOutcome<string>>(
                new BridgeOutcome<string>.Rejected("Invalid relative path."));
        }

        string rootFull = Path.GetFullPath(config.AllowedAssetsRoot);
        string rootWithSep = rootFull.EndsWith(Path.DirectorySeparatorChar)
            ? rootFull
            : rootFull + Path.DirectorySeparatorChar;
        string candidate = Path.GetFullPath(Path.Combine(rootFull, relativePath));

        if (!candidate.StartsWith(rootWithSep, StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult<BridgeOutcome<string>>(
                new BridgeOutcome<string>.Rejected("Path escapes allowed assets directory."));
        }

        bool exists = File.Exists(candidate);
        return Task.FromResult<BridgeOutcome<string>>(
            new BridgeOutcome<string>.Ok(exists ? "present" : "missing"));
    }

    private BridgeOutcome<string> ClearSession()
    {
        secureStorage.Remove(SessionTokenKey);
        return new BridgeOutcome<string>.Ok("cleared");
    }

    public void Dispose()
    {
        _disposed = true;
    }
}
