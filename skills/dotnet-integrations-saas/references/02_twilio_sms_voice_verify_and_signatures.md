# Twilio SMS, Voice, Verify & Signature Checks (.NET 8--10)

## Contents

- [1. DI Setup & `ITwilioRestClient`](#1-di-setup--ittwiliorestclient)
- [2. Channels: SMS, MMS, WhatsApp, Voice & Verify](#2-channels-sms-mms-whatsapp-voice--verify)
- [3. Webhook Signature Verification (`RequestValidator`)](#3-webhook-signature-verification-requestvalidator)
- [4. Security, Rate Limiting & Error Handling](#4-security-rate-limiting--error-handling)

## 1. DI Setup & `ITwilioRestClient`

Register `ITwilioRestClient` via DI from validated options loaded out of a
secret store. Avoid calling global `TwilioClient.Init(...)` inside web apps so
services stay testable and multi-account safe.

```csharp
using Microsoft.Extensions.Options;
using Twilio.Clients;
using Twilio.Rest.Api.V2010.Account;
using Twilio.Types;

internal sealed record TwilioOptions(
    string AccountSid,
    string AuthToken,
    string FromPhoneE164);

internal sealed class SmsDispatcher(
    ITwilioRestClient client,
    IOptions<TwilioOptions> options)
{
    internal async Task<string> SendAsync(string toE164, string body, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        MessageResource message = await MessageResource.CreateAsync(
            to: new PhoneNumber(toE164),
            from: new PhoneNumber(options.Value.FromPhoneE164),
            body: body,
            client: client).ConfigureAwait(false);

        return message.Sid;
    }
}
```

## 2. Channels: SMS, MMS, WhatsApp, Voice & Verify

| Channel | Addressing | Resource |
| --- | --- | --- |
| SMS / MMS | E.164 (`+15551234567`) | `MessageResource` |
| WhatsApp | `whatsapp:+15551234567` | `MessageResource` |
| Voice | E.164 + TwiML URL/payload | `CallResource` |
| OTP verification | E.164 + Verify service SID | `VerificationResource` / `VerificationCheckResource` |

Prefer **Twilio Verify** for OTP workflows rather than custom code generation
so carrier fraud checks and resend throttling are managed centrally.

## 3. Webhook Signature Verification (`RequestValidator`)

Every Twilio webhook carries an `X-Twilio-Signature` header computed over the
**exact external HTTPS URL** and sorted form POST parameters using your
`AuthToken`. Reconstruct the canonical URL from trusted reverse-proxy
configuration (configured `PublicBaseUrl` + path + query string) rather than
blindly trusting arbitrary `Host` or `X-Forwarded-Host` headers.

## 4. Security, Rate Limiting & Error Handling

- Rate-limit user-triggered SMS/OTP endpoints per user, IP, and phone prefix
  to prevent SMS-pumping cost spikes.
- Catch `Twilio.Exceptions.ApiException` and log `ex.Code` without logging
  auth tokens, OTP codes, or full message bodies.
- Build TwiML responses via `MessagingResponse` / `VoiceResponse` so text is
  XML-encoded safely (never concatenate raw strings into XML).
- Use Twilio test credentials in non-production environments and configure
  billing anomaly alerts.
