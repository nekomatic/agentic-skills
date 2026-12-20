# Stripe PaymentIntents, Idempotency & Webhooks (.NET 8--10)

## Contents

- [1. PaymentIntents & Deterministic Idempotency](#1-paymentintents--deterministic-idempotency)
- [2. Webhook Signature Verification & Event Dispatch](#2-webhook-signature-verification--event-dispatch)
- [3. Subscriptions & Cancellation Semantics](#3-subscriptions--cancellation-semantics)
- [4. Error Categorization & Testing](#4-error-categorization--testing)

## 1. PaymentIntents & Deterministic Idempotency

Always use the **PaymentIntents** API (SCA/3DS compatible) rather than legacy
Charges. Pass a deterministic `RequestOptions.IdempotencyKey` derived from your
order/attempt ID so network retries never double-charge customers.

```csharp
using Stripe;

internal sealed record CreateIntentRequest(
    string OrderId,
    string CustomerId,
    long AmountCents,
    string Currency);

internal sealed class StripePaymentGateway(IStripeClient stripeClient)
{
    private readonly PaymentIntentService _intents = new(stripeClient);

    internal async Task<PaymentIntent> CreateIntentAsync(
        CreateIntentRequest request,
        CancellationToken ct)
    {
        if (request.AmountCents <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(request), "Amount must be positive.");
        }

        var options = new PaymentIntentCreateOptions
        {
            Amount = request.AmountCents,
            Currency = request.Currency.ToLowerInvariant(),
            Customer = request.CustomerId,
            AutomaticPaymentMethods = new PaymentIntentAutomaticPaymentMethodsOptions
            {
                Enabled = true
            },
            Metadata = new Dictionary<string, string>
            {
                ["order_id"] = request.OrderId
            }
        };

        var requestOptions = new RequestOptions
        {
            IdempotencyKey = $"pi-order-{request.OrderId}"
        };

        return await _intents.CreateAsync(options, requestOptions, ct).ConfigureAwait(false);
    }
}
```

Inject `IStripeClient` via DI instead of mutating global
`StripeConfiguration.ApiKey` when running multi-tenant services or parallel
tests.

## 2. Webhook Signature Verification & Event Dispatch

- Read the **exact raw UTF-8 body** with an explicit byte cap (e.g., `256 KiB`)
  before deserialization.
- Verify `Stripe-Signature` using `EventUtility.ConstructEvent` with explicit
  timestamp tolerance (default `300` seconds).
- Use C# pattern matching (`is PaymentIntent intent`) -- **never** `as ...!`
  null-forgiving casts.
- Deduplicate using `stripeEvent.Id` inside a persistent store before applying
  side effects.

## 3. Subscriptions & Cancellation Semantics

- Create subscriptions with `PaymentBehavior = "default_incomplete"` and
  expand `latest_invoice.payment_intent` so clients confirm payment explicitly.
- Default customer cancellations to `CancelAtPeriodEnd = true` so access
  remains intact through the paid billing period.

## 4. Error Categorization & Testing

Switch on `StripeException.StripeError.Type`:

- `card_error`: Safe decline code for end-user display.
- `invalid_request_error`: Log code internally; return generic `400`.
- `rate_limit_error`: Retry with jittered backoff and same `IdempotencyKey`.
- `authentication_error`: Alert operations; never disclose secret details.

Test with Stripe test mode cards (`4242...4242`) and `stripe listen` CLI
forwarding -- never live keys in development or CI.
