// Licensed under the MIT License.
// Original .NET 8-10 skeleton: immutable DTOs and STJ source-gen context.

using System.Text.Json.Serialization;

namespace Example.HttpClient.Catalog;

public sealed record CatalogItemDto(
    int Id,
    string Sku,
    string DisplayName,
    decimal UnitPrice);

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(CatalogItemDto))]
[JsonSerializable(typeof(IReadOnlyList<CatalogItemDto>))]
internal sealed partial class CatalogJsonContext : JsonSerializerContext;
