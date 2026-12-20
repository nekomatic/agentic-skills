using HotChocolate;
using HotChocolate.Authorization;
using HotChocolate.Data;
using HotChocolate.Data.Filters;
using HotChocolate.Types;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Example.Data.GraphQlCatalog;

internal sealed class ProductFilterType : FilterInputType<Product>
{
    protected override void Configure(IFilterInputTypeDescriptor<Product> descriptor)
    {
        descriptor.BindFieldsExplicitly();
        descriptor.Field(p => p.Name);
        descriptor.Field(p => p.Price);
        descriptor.Field(p => p.CategoryId);
    }
}

internal sealed class CatalogQuery
{
    [UsePaging(MaxPageSize = 100, DefaultPageSize = 25, IncludeTotalCount = true)]
    [UseProjection]
    [UseFiltering(typeof(ProductFilterType))]
    [UseSorting]
    public IQueryable<ProductDto> GetProducts(CatalogDbContext db) =>
        db.Products
            .AsNoTracking()
            .OrderBy(p => p.Id)
            .Select(p => new ProductDto(p.Id, p.Name, p.Price, p.CategoryId));
}

internal sealed class CatalogMutation
{
    [Authorize]
    public async Task<CreateProductPayload> CreateProductAsync(
        CreateProductInput input,
        IDbContextFactory<CatalogDbContext> contextFactory,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.Name) || input.Price < 0m)
        {
            return new CreateProductPayload(
                Product: null,
                Errors: [new UserError("Product name is required and price must be non-negative.", "INVALID_INPUT")]);
        }

        await using var db = await contextFactory.CreateDbContextAsync(ct);
        var categoryExists = await db.Categories
            .AsNoTracking()
            .AnyAsync(c => c.Id == input.CategoryId, ct);

        if (!categoryExists)
        {
            return new CreateProductPayload(
                Product: null,
                Errors: [new UserError("Referenced category does not exist.", "CATEGORY_NOT_FOUND")]);
        }

        var entity = new Product
        {
            Id = 0,
            Name = input.Name.Trim(),
            Price = input.Price,
            CategoryId = input.CategoryId
        };

        db.Products.Add(entity);
        await db.SaveChangesAsync(ct);

        var dto = new ProductDto(entity.Id, entity.Name, entity.Price, entity.CategoryId);
        return new CreateProductPayload(dto, []);
    }
}

[ExtendObjectType(typeof(ProductDto))]
internal sealed class ProductExtensions
{
    public Task<CategoryDto?> GetCategoryAsync(
        [Parent] ProductDto product,
        CategoryBatchDataLoader loader,
        CancellationToken ct) =>
        loader.LoadAsync(product.CategoryId, ct);
}

internal static class CatalogGraphQlRegistration
{
    public static IServiceCollection AddCatalogGraphQl(
        this IServiceCollection services,
        string connectionString)
    {
        services.AddDbContextFactory<CatalogDbContext>(options =>
            options.UseNpgsql(connectionString, npgsql =>
                npgsql.EnableRetryOnFailure(maxRetryCount: 3)));

        services.AddGraphQLServer()
            .AddAuthorization()
            .AddQueryType<CatalogQuery>()
            .AddMutationType<CatalogMutation>()
            .AddTypeExtension<ProductExtensions>()
            .AddDataLoader<CategoryBatchDataLoader>()
            .AddFiltering()
            .AddSorting()
            .AddProjections()
            .ModifyCostOptions(o => o.EnforceCostLimits = true);

        return services;
    }
}
