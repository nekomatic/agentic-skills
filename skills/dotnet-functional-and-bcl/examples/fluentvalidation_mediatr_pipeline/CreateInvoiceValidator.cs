using FluentValidation;

namespace Example.InvoicePipeline;

internal sealed class CreateInvoiceValidator : AbstractValidator<CreateInvoiceCommand>
{
    private static readonly HashSet<string> SupportedCurrencies =
        new(["USD", "EUR", "GBP"], StringComparer.Ordinal);

    private static readonly HashSet<string> SupportedGateways =
        new(["stripe", "adyen"], StringComparer.Ordinal);

    public CreateInvoiceValidator()
    {
        RuleFor(x => x.TenantId)
            .NotEmpty()
            .MaximumLength(64);

        RuleFor(x => x.Currency)
            .Must(static c => SupportedCurrencies.Contains(c))
            .WithMessage("Currency must be USD, EUR, or GBP.");

        RuleFor(x => x.GatewayKey)
            .Must(static k => SupportedGateways.Contains(k))
            .WithMessage("GatewayKey must be stripe or adyen.");

        RuleFor(x => x.Lines)
            .Must(static lines => !lines.IsDefaultOrEmpty && lines.Length <= 200)
            .WithMessage("Invoice must contain between 1 and 200 lines.");

        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.Description).NotEmpty().MaximumLength(200);
            line.RuleFor(l => l.Quantity).GreaterThan(0);
            line.RuleFor(l => l.UnitPrice).GreaterThan(0m);
        });
    }
}
