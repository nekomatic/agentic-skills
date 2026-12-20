using System.Buffers;
using System.IO.Pipelines;
using MemoryPack;
using MemoryPack.Compression;
using MemoryPack.Streaming;

namespace Example.Data.StjMemoryPackAot;

[MemoryPackable]
internal readonly partial record struct TradeTick(
    long TimestampTicks,
    int SymbolId,
    double Price,
    int Size);

[MemoryPackable(GenerateType.VersionTolerant)]
internal sealed partial class AccountSnapshot
{
    [MemoryPackOrder(0)]
    public required Guid AccountId { get; init; }

    [MemoryPackOrder(1)]
    public required decimal Balance { get; init; }

    [MemoryPackOrder(2)]
    public string? CurrencyCode { get; init; }
}

internal readonly record struct SkuCode(string Value)
{
    public static bool TryParse(string? raw, out SkuCode code)
    {
        if (string.IsNullOrWhiteSpace(raw) || raw.Length > 32)
        {
            code = default;
            return false;
        }

        code = new SkuCode(raw.Trim().ToUpperInvariant());
        return true;
    }
}

internal sealed class SkuCodeFormatter : MemoryPackFormatter<SkuCode>
{
    public override void Serialize<TBufferWriter>(
        ref MemoryPackWriter<TBufferWriter> writer,
        scoped ref SkuCode value) =>
        writer.WriteString(value.Value);

    public override void Deserialize(
        ref MemoryPackReader reader,
        scoped ref SkuCode value)
    {
        var raw = reader.ReadString();
        if (!SkuCode.TryParse(raw, out value))
            throw new MemoryPackSerializationException("Invalid SkuCode payload.");
    }
}

internal static class InternalTickTransport
{
    private const int MaxDecompressedBytes = 8 * 1024 * 1024;

    public static async Task ConsumeStreamBoundedAsync(
        PipeReader reader,
        int maxItems,
        Func<TradeTick, CancellationToken, ValueTask> onTick,
        CancellationToken ct)
    {
        var seen = 0;
        await foreach (var tick in MemoryPackStreamingSerializer.DeserializeAsync<TradeTick>(
            reader,
            bufferAtLeast: 4096,
            readMinimumSize: 8192,
            cancellationToken: ct))
        {
            if (++seen > maxItems)
                throw new InvalidDataException($"Stream exceeded max item cap ({maxItems}).");
            await onTick(tick, ct);
        }
    }

    public static AccountSnapshot? ReadCompressedSnapshot(ReadOnlySequence<byte> compressed)
    {
        using var decompressor = new BrotliDecompressor();
        var decompressed = decompressor.Decompress(compressed, MaxDecompressedBytes);
        return MemoryPackSerializer.Deserialize<AccountSnapshot>(
            decompressed,
            MemoryPackSerializerOptions.Utf8);
    }
}
