namespace Example.CustomerCache;

internal sealed record CustomerEntity
{
    public required CustomerId Id { get; init; }
    public required string TenantId { get; init; }
    public required string DisplayName { get; init; }
    public required string Email { get; init; }
    public required CustomerTier Tier { get; init; }
    public bool IsAdmin { get; init; }
}

internal enum CustomerTier
{
    Standard,
    Preferred,
    Enterprise
}

internal enum CustomerTierDto
{
    Standard,
    Preferred,
    Enterprise
}

internal sealed record CustomerSummaryDto(
    Guid Id,
    string DisplayName,
    string Email,
    CustomerTierDto Tier);

internal sealed record UpdateCustomerProfileRequest(
    string DisplayName,
    string Email);
