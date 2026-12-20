using Riok.Mapperly.Abstractions;

namespace Example.CustomerCache;

[Mapper(
    EnumMappingStrategy = EnumMappingStrategy.ByName,
    RequiredMappingStrategy = RequiredMappingStrategy.Target)]
internal static partial class CustomerMapper
{
    internal static CustomerSummaryDto ToSummaryDto(CustomerEntity entity) =>
        MapCore(entity) with { DisplayName = entity.DisplayName.Trim() };

    [MapperIgnoreSource(nameof(CustomerEntity.TenantId))]
    [MapperIgnoreSource(nameof(CustomerEntity.IsAdmin))]
    private static partial CustomerSummaryDto MapCore(CustomerEntity entity);

    private static Guid UnwrapId(CustomerId id) => id.Value;
}
