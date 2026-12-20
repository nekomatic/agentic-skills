using Microsoft.EntityFrameworkCore;

namespace Example.Data.GraphQlCatalog;

internal sealed class Product
{
    public required int Id { get; init; }
    public required string Name { get; set; }
    public required decimal Price { get; set; }
    public required int CategoryId { get; set; }
}

internal sealed class Category
{
    public required int Id { get; init; }
    public required string Name { get; set; }
}

internal sealed class CatalogDbContext(DbContextOptions<CatalogDbContext> options) : DbContext(options)
{
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Category> Categories => Set<Category>();
}

internal sealed record ProductDto(int Id, string Name, decimal Price, int CategoryId);
internal sealed record CategoryDto(int Id, string Name);
internal sealed record CreateProductInput(string Name, decimal Price, int CategoryId);
internal sealed record UserError(string Message, string Code);
internal sealed record CreateProductPayload(ProductDto? Product, IReadOnlyList<UserError> Errors);
