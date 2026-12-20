using System.Collections.Immutable;
using ErrorOr;
using MediatR;

namespace Example.InvoicePipeline;

internal sealed record InvoiceLineDto(string Description, int Quantity, decimal UnitPrice);

internal sealed record CreateInvoiceCommand(
    string TenantId,
    string Currency,
    string GatewayKey,
    ImmutableArray<InvoiceLineDto> Lines) : IRequest<ErrorOr<InvoiceReceipt>>;

internal sealed record InvoiceReceipt(
    Guid InvoiceId,
    string TenantId,
    string Currency,
    decimal Total,
    DateTimeOffset IssuedAtUtc);

internal interface IPaymentGateway
{
    Task<ErrorOr<string>> AuthorizeAsync(string tenantId, decimal amount, string currency, CancellationToken ct);
}

internal sealed class StripePaymentGateway : IPaymentGateway
{
    public Task<ErrorOr<string>> AuthorizeAsync(
        string tenantId,
        decimal amount,
        string currency,
        CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult<ErrorOr<string>>($"stripe:{tenantId}:{amount:F2}:{currency}");
    }
}

internal sealed class AdyenPaymentGateway : IPaymentGateway
{
    public Task<ErrorOr<string>> AuthorizeAsync(
        string tenantId,
        decimal amount,
        string currency,
        CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult<ErrorOr<string>>($"adyen:{tenantId}:{amount:F2}:{currency}");
    }
}
