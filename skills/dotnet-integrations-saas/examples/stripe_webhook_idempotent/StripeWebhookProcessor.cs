using System.Text;
using Microsoft.Extensions.Options;
using Stripe;

namespace Example.StripeWebhook;

internal sealed record StripeWebhookOptions(
    string CurrentSigningSecret,
    string? PreviousSigningSecret,
    int MaxBodyBytes = 262_144,
    int ToleranceSeconds = 300);

internal interface IWebhookEventLedger
{
    ValueTask<bool> TryAcquireAsync(string provider, string eventId, CancellationToken ct);
}

internal interface IOrderPaymentHandler
{
    ValueTask MarkPaidAsync(string orderId, string paymentIntentId, CancellationToken ct);
}

internal sealed class StripeWebhookProcessor(
    IOptions<StripeWebhookOptions> options,
    IWebhookEventLedger ledger,
    IOrderPaymentHandler orders)
{
    internal async Task<int> ProcessAsync(HttpRequest request, CancellationToken ct)
    {
        if (request.ContentLength is long len && len > options.Value.MaxBodyBytes)
        {
            return StatusCodes.Status413PayloadTooLarge;
        }

        string signature = request.Headers["Stripe-Signature"].ToString();
        if (string.IsNullOrWhiteSpace(signature))
        {
            return StatusCodes.Status400BadRequest;
        }

        string payload = await ReadBoundedUtf8Async(request.Body, options.Value.MaxBodyBytes, ct)
            .ConfigureAwait(false);

        if (!TryVerifyEvent(payload, signature, options.Value, out Event? stripeEvent) || stripeEvent is null)
        {
            return StatusCodes.Status400BadRequest;
        }

        bool isFirstDelivery = await ledger.TryAcquireAsync("stripe", stripeEvent.Id, ct)
            .ConfigureAwait(false);
        if (!isFirstDelivery)
        {
            return StatusCodes.Status200OK;
        }

        if (string.Equals(stripeEvent.Type, EventTypes.PaymentIntentSucceeded, StringComparison.Ordinal) &&
            stripeEvent.Data.Object is PaymentIntent intent &&
            intent.Metadata.TryGetValue("order_id", out string? orderId))
        {
            await orders.MarkPaidAsync(orderId, intent.Id, ct).ConfigureAwait(false);
        }

        return StatusCodes.Status200OK;
    }

    private static bool TryVerifyEvent(
        string payload,
        string signature,
        StripeWebhookOptions cfg,
        out Event? verifiedEvent)
    {
        if (TryConstruct(payload, signature, cfg.CurrentSigningSecret, cfg.ToleranceSeconds, out verifiedEvent))
        {
            return true;
        }

        if (!string.IsNullOrWhiteSpace(cfg.PreviousSigningSecret) &&
            TryConstruct(payload, signature, cfg.PreviousSigningSecret, cfg.ToleranceSeconds, out verifiedEvent))
        {
            return true;
        }

        verifiedEvent = null;
        return false;
    }

    private static bool TryConstruct(
        string payload,
        string signature,
        string secret,
        int toleranceSeconds,
        out Event? stripeEvent)
    {
        try
        {
            stripeEvent = EventUtility.ConstructEvent(
                payload,
                signature,
                secret,
                tolerance: toleranceSeconds);
            return true;
        }
        catch (StripeException)
        {
            stripeEvent = null;
            return false;
        }
    }

    private static async Task<string> ReadBoundedUtf8Async(
        Stream body,
        int maxBytes,
        CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        byte[] chunk = new byte[8192];
        int total = 0;
        int read;
        while ((read = await body.ReadAsync(chunk, ct).ConfigureAwait(false)) > 0)
        {
            total += read;
            if (total > maxBytes)
            {
                throw new InvalidOperationException("Webhook body exceeded maximum allowed bytes.");
            }

            buffer.Write(chunk, 0, read);
        }

        return Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
    }
}
