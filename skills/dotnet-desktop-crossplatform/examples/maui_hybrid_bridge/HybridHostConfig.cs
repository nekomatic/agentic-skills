namespace CrossPlatformDesktop.MauiHybrid;

internal sealed record HybridHostConfig
{
    public required Uri ApiBaseAddress { get; init; }
    public required string AllowedAssetsRoot { get; init; }
    public required int MaxBridgePayloadBytes { get; init; }
    public required IReadOnlySet<string> AllowedBridgeCommands { get; init; }

    internal static HybridHostConfig CreateDefault(string appDataDir) =>
        new()
        {
            ApiBaseAddress = new Uri("https://api.example.invalid/"),
            AllowedAssetsRoot = Path.GetFullPath(Path.Combine(appDataDir, "assets")),
            MaxBridgePayloadBytes = 16 * 1024,
            AllowedBridgeCommands = new HashSet<string>(StringComparer.Ordinal)
            {
                "status.read",
                "session.clear"
            }
        };
}

internal sealed record BridgeCommandRequest
{
    public required string Command { get; init; }
    public required string RelativePath { get; init; }
}

internal abstract record BridgeOutcome<T>
{
    internal sealed record Ok(T Value) : BridgeOutcome<T>;
    internal sealed record Rejected(string Reason) : BridgeOutcome<T>;
}
