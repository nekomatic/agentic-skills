// MIT License - Original .NET 9 Playwright web-first assertion E2E test skeleton
using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Contoso.Testing.E2e;

internal sealed class CheckoutFlowTests
{
    public async Task Checkout_Displays_Confirmation_Without_Sleeps(
        IPage page,
        string appBaseUrl,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var paymentStub = new StubPaymentServer();
        paymentStub.StubAuthorizedCharge("pay-1001");

        await page.GotoAsync($"{appBaseUrl}/checkout");
        await page.GetByRole(AriaRole.Button, new() { Name = "Pay now" }).ClickAsync();

        // Web-first assertion retries until visible or timeout; no Task.Delay needed.
        await Assertions.Expect(page.GetByTestId("order-confirmation"))
            .ToHaveTextAsync(new Regex("Authorized"));
        await Assertions.Expect(page.GetByRole(AriaRole.Status))
            .ToBeVisibleAsync();

        if (paymentStub.ChargeRequestCount() != 1)
        {
            throw new InvalidOperationException("Expected exactly one charge request.");
        }
    }
}
