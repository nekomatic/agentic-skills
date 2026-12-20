using ErrorOr;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace Example.InvoicePipeline;

internal sealed class InvoiceOptions
{
    public string WebhookEndpoint { get; init; } = string.Empty;
    public int TimeoutSeconds { get; init; } = 30;
}

internal sealed class CreateInvoiceHandler(
    [FromKeyedServices("stripe")] IPaymentGateway stripe,
    [FromKeyedServices("adyen")] IPaymentGateway adyen,
    TimeProvider timeProvider)
    : IRequestHandler<CreateInvoiceCommand, ErrorOr<InvoiceReceipt>>
{
    public async Task<ErrorOr<InvoiceReceipt>> Handle(
        CreateInvoiceCommand request,
        CancellationToken ct)
    {
        decimal total = request.Lines.Sum(static l => l.Quantity * l.UnitPrice);

        IPaymentGateway gateway;
        if (string.Equals(request.GatewayKey, "stripe", StringComparison.Ordinal))
        {
            gateway = stripe;
        }
        else if (string.Equals(request.GatewayKey, "adyen", StringComparison.Ordinal))
        {
            gateway = adyen;
        }
        else
        {
            return Error.Validation("Invoice.UnsupportedGateway", "Unsupported payment gateway key.");
        }

        ErrorOr<string> authResult = await gateway
            .AuthorizeAsync(request.TenantId, total, request.Currency, ct)
            .ConfigureAwait(false);

        if (authResult.IsError)
        {
            return authResult.Errors;
        }

        DateTimeOffset nowUtc = timeProvider.GetUtcNow();
        return new InvoiceReceipt(
            InvoiceId: Guid.CreateVersion7(nowUtc),
            TenantId: request.TenantId,
            Currency: request.Currency,
            Total: total,
            IssuedAtUtc: nowUtc);
    }
}

internal static class ServiceRegistration
{
    internal static IServiceCollection AddInvoicePipeline(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddKeyedSingleton<IPaymentGateway, StripePaymentGateway>("stripe");
        services.AddKeyedSingleton<IPaymentGateway, AdyenPaymentGateway>("adyen");

        services.AddOptions<InvoiceOptions>()
            .BindConfiguration("Invoicing")
            .Validate(
                static o => Uri.TryCreate(o.WebhookEndpoint, UriKind.Absolute, out Uri? uri)
                    && string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase),
                "Invoicing:WebhookEndpoint must be an absolute HTTPS URI.")
            .Validate(
                static o => o.TimeoutSeconds is >= 1 and <= 120,
                "Invoicing:TimeoutSeconds must be between 1 and 120.")
            .ValidateOnStart();

        // Explicit validator and behavior registrations avoid reflection scans and dynamic dispatch.
        services.AddScoped<IValidator<CreateInvoiceCommand>, CreateInvoiceValidator>();
        services.AddScoped<IPipelineBehavior<CreateInvoiceCommand, ErrorOr<InvoiceReceipt>>, ValidationBehavior<CreateInvoiceCommand, InvoiceReceipt>>();

        // Note: MediatR v12.x is Apache-2.0; review licensing before adopting v13+.
        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssemblyContaining<CreateInvoiceCommand>();
        });

        return services;
    }
}
