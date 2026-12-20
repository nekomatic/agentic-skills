using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace CrossPlatformDesktop.UnoMvux;

internal sealed record CatalogEntry
{
    public required string Code { get; init; }
    public required string Title { get; init; }
    public required decimal Price { get; init; }
}

internal sealed record CatalogSelection(string Code);

internal sealed record CatalogApiOptions
{
    public required Uri BaseAddress { get; init; }
    public required TimeSpan Timeout { get; init; }
}

internal abstract record CatalogOutcome<T>
{
    internal sealed record Ok(T Value) : CatalogOutcome<T>;
    internal sealed record Failed(int StatusCode, string Reason) : CatalogOutcome<T>;
}

[JsonSourceGenerationOptions(PropertyNameCaseInsensitive = true)]
[JsonSerializable(typeof(CatalogEntry))]
[JsonSerializable(typeof(ImmutableArray<CatalogEntry>))]
internal sealed partial class CatalogJsonContext : JsonSerializerContext;
