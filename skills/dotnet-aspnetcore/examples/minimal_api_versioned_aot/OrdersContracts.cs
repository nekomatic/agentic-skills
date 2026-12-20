using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Validation;

namespace MinimalApiAot;

[ValidatableType]
internal sealed record CreateOrderRequest(
    [property: Required, StringLength(64, MinimumLength = 2)] string Sku,
    [property: Range(1, 500)] int Quantity);

internal sealed record OrderDto(int Id, string Sku, int Quantity, DateTimeOffset CreatedAtUtc);

internal sealed record PagedResult<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalCount);

internal interface IOrderStore
{
    ValueTask<OrderDto?> FindOwnedAsync(string subjectId, int id, CancellationToken ct);
    ValueTask<PagedResult<OrderDto>> ListOwnedAsync(string subjectId, int page, int pageSize, CancellationToken ct);
    ValueTask<OrderDto> CreateAsync(string subjectId, CreateOrderRequest request, CancellationToken ct);
}
