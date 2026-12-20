// Licensed under the MIT License.
// Original .NET 8-10 skeleton: immutable DTOs and STJ source-gen context
// for a Native AOT Refit client.

using System.Text.Json.Serialization;

namespace Example.HttpClient.Inventory;

public sealed record InventoryItemDto(
    Guid Id,
    string Sku,
    int AvailableQuantity);

public sealed record InventoryPageDto(
    IReadOnlyList<InventoryItemDto> Items,
    string? ContinuationToken);

public sealed record UploadReceiptDto(
    string DocumentId,
    long SizeBytes);

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(InventoryItemDto))]
[JsonSerializable(typeof(InventoryPageDto))]
[JsonSerializable(typeof(UploadReceiptDto))]
internal sealed partial class InventoryJsonContext : JsonSerializerContext;
