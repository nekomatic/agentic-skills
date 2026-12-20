// Licensed under the MIT License.
// Original .NET 8-10 skeleton: declarative Refit interface with explicit
// CancellationToken, typed query/route bindings, StreamPart, and IApiResponse.

using Refit;

namespace Example.HttpClient.Inventory;

[Headers("Accept: application/json")]
public interface IInventoryApi
{
    [Get("/api/inventory/{id}")]
    Task<IApiResponse<InventoryItemDto>> GetByIdAsync(Guid id, CancellationToken ct);

    [Get("/api/inventory")]
    Task<IApiResponse<InventoryPageDto>> ListPageAsync(
        [AliasAs("continuationToken")] string? continuationToken,
        [Query(CollectionFormat.Multi)] IReadOnlyList<string>? tags,
        CancellationToken ct);

    [Multipart]
    [Post("/api/inventory/documents")]
    Task<IApiResponse<UploadReceiptDto>> UploadDocumentAsync(
        [AliasAs("file")] StreamPart file,
        [AliasAs("category")] string category,
        CancellationToken ct);
}
