---
name: dotnet-integrations-saas
description: >-
  Integrate payment billing and cloud communications SaaS APIs safely in .NET 8
  to .NET 10 services with cryptographic webhook verification, replay protection,
  and idempotency. USE FOR: Stripe PaymentIntents, subscriptions, RequestOptions
  IdempotencyKey, EventUtility.ConstructEvent HMAC webhook checks, Twilio SMS,
  voice, WhatsApp, Verify OTP, RequestValidator signature filters, and webhook
  secret rotation. DO NOT USE FOR: ASP.NET Core OIDC authentication, general
  outbound HttpClient policies, document/email libraries, game engines, or
  standalone read-only PR audits.
license: MIT
compatibility: ".NET 8, .NET 9, .NET 10 (C# 12/13/14). Passive engineering skill; no build or live SaaS API calls required."
metadata:
  style: tech
---

# .NET SaaS Integrations: Payments & Communications (.NET 8--10)

This thematic skill consolidates production integration patterns for **Stripe**
payments/subscriptions and **Twilio** SMS/voice/WhatsApp/Verify webhooks across
`.NET 8`, `.NET 9`, and `.NET 10` services.

## Version, Security & API Boundary

- **Target frameworks**: Target `net8.0`, `net9.0`, and `net10.0` exclusively.
  Exclude post-`.NET 10` previews and TFMs.
- **Zero-trust webhook boundary**: Treat every inbound Stripe or Twilio webhook
  request as unauthenticated internet traffic until cryptographic signature
  verification succeeds over the **exact raw body** or **canonical request URL
  and form fields**.
- **Secrets management**: Load `Stripe:SecretKey`, `Stripe:WebhookSecret`,
  `Twilio:AccountSid`, and `Twilio:AuthToken` from environment variables or a
  secret manager (Key Vault / Secrets Manager). Never hardcode keys in source
  or committed JSON files.
- **Payments API baseline**: Use Stripe **PaymentIntents** (SCA/3DS-ready) with
  explicit `RequestOptions.IdempotencyKey` -- never legacy Charges.
- **Messaging API baseline**: Inject `ITwilioRestClient` via DI (never rely on
  global `TwilioClient.Init` in multi-tenant or testable apps) and use Twilio
  Verify for OTP workflows instead of custom token generators.

## How to Use This Skill

1. Identify the provider (Stripe billing, Twilio messaging/voice/Verify, or
   shared webhook security/replay protection).
2. Read the **Mental Model** invariants below before writing endpoints or
   service wrappers.
3. Open only the single matching reference file from the **Capability Index**.
4. Inspect the matching skeleton under [examples/README.md](examples/README.md)
   for complete filter and idempotency wiring.
5. Walk the **Pre-Flight Checklist** before deploying any payment or messaging
   webhook.

## Mental Model -- Six Invariants

1. **Verify signatures before parsing or mutating state.** Validate Stripe
   `Stripe-Signature` via `EventUtility.ConstructEvent` on the raw request body
   and Twilio `X-Twilio-Signature` via `RequestValidator.Validate` over the
   public HTTPS URL and form parameters.
2. **Idempotency protects both outbound retries and inbound webhooks.** Attach a
   deterministic `RequestOptions.IdempotencyKey` to every payment-creating call
   and persist processed webhook event IDs (`stripeEvent.Id` / `MessageSid`)
   inside the same transaction as side effects.
3. **Replay windows and dual-secret rotation prevent outages and spoofing.**
   Keep timestamp tolerance tight (e.g., 300 seconds on Stripe) and validate
   against `[currentSecret, previousSecret]` during rolling secret rotations.
4. **Never leak provider errors or PII to callers.** Switch on
   `StripeException.StripeError.Type` and `Twilio.Exceptions.ApiException.Code`
   to map safe, sanitized messages; never log card data, auth tokens, or full
   webhook payloads.
5. **Rate-limit user-triggered outbound spend.** Protect SMS/OTP resend and
   checkout creation endpoints with per-user and per-IP rate limits to stop
   SMS pumping and billing abuse.
6. **Test exclusively with sandboxes and typed contracts.** Use Stripe test
   cards/CLI forwarding and Twilio test credentials in non-production. Default
   wrapper classes to `internal sealed` with explicit `CancellationToken` and
   zero unflagged `null!`/`default!`/`!.`.

## Capability Index

- [01_stripe_paymentintents_and_webhooks.md](references/01_stripe_paymentintents_and_webhooks.md):
  Stripe `PaymentIntentService`, deterministic `IdempotencyKey`,
  `EventUtility.ConstructEvent` HMAC verification, `default_incomplete`
  subscriptions, `CancelAtPeriodEnd`, and `StripeException` mapping.
- [02_twilio_sms_voice_verify_and_signatures.md](references/02_twilio_sms_voice_verify_and_signatures.md):
  DI-injected `ITwilioRestClient`, E.164 normalization, SMS/MMS/WhatsApp/Voice
  TwiML, Twilio Verify OTP, `RequestValidator`, and `ApiException` handling.
- [03_webhook_replay_protection_and_rotation.md](references/03_webhook_replay_protection_and_rotation.md):
  Replay-window enforcement, idempotency ledger pattern, dual-secret rolling
  rotation, reverse-proxy URL reconstruction, raw-body caps, and Bad-to-Good
  hardening diffs.

## Common Task Playbooks

| Task | References to Open | Matching Example |
| --- | --- | --- |
| Create idempotent Stripe PaymentIntents | `01`, `03` | `examples/stripe_webhook_idempotent/` |
| Verify and deduplicate Stripe webhooks | `01`, `03` | `examples/stripe_webhook_idempotent/` |
| Send SMS, WhatsApp, or Verify OTP via Twilio | `02` | -- |
| Validate Twilio webhook signatures in ASP.NET Core | `02`, `03` | `examples/twilio_signature_filter/` |
| Rotate webhook secrets without dropping events | `03` | `examples/stripe_webhook_idempotent/` |

## Pre-Flight Checklist

- [ ] Target TFM is strictly `net8.0`, `net9.0`, or `net10.0`.
- [ ] All Stripe/Twilio secrets are loaded from environment variables or a secret manager (zero committed keys).
- [ ] Every Stripe webhook reads the raw body with a strict size cap, validates `Stripe-Signature` via `EventUtility.ConstructEvent` with tolerance, and checks processed event IDs idempotently.
- [ ] Every payment-creating Stripe API call passes a deterministic `RequestOptions.IdempotencyKey`.
- [ ] Every Stripe webhook cast checks pattern match (`if (stripeEvent.Data.Object is PaymentIntent intent)`) instead of `as ...!` null-forgiving operators.
- [ ] `ITwilioRestClient` is injected via DI (zero global `TwilioClient.Init` calls in web services).
- [ ] Every Twilio webhook endpoint validates `X-Twilio-Signature` using `RequestValidator` against the canonical external HTTPS URL (proxy-aware).
- [ ] User-triggered OTP/SMS and checkout endpoints enforce strict rate limiting.
- [ ] Phone numbers are normalized to E.164 (`+15551234567`) and outbound TwiML escapes untrusted text.
- [ ] Raw webhook bodies, auth headers, and provider secrets are excluded from logs and traces.
- [ ] All service and endpoint filter classes default to `internal sealed` with explicit `CancellationToken` propagation.
- [ ] Automated tests use Stripe test mode / Twilio test credentials and cover invalid signature (`400`/`403`), replay, and duplicate-delivery cases.

## Provider Contract Summary

| Provider | Primary SDK | Signature Header | Replay / Idempotency Mechanism |
| --- | --- | --- | --- |
| Stripe | `Stripe.net` | `Stripe-Signature` | `EventUtility.ConstructEvent` tolerance (`300s`) + `RequestOptions.IdempotencyKey` + `event.Id` ledger |
| Twilio | `Twilio` | `X-Twilio-Signature` | `RequestValidator.Validate` over canonical HTTPS URL + form params + `MessageSid` ledger |

## Symptom-to-Fix Diagnostics

| Symptom | Likely Root Cause | Remediation |
| --- | --- | --- |
| Stripe signature fails in production | Body mutated by JSON middleware/encoding | Read raw UTF-8 request bytes before model binding |
| Duplicate orders marked paid | Missing webhook deduplication | Persist unique `(Provider, EventId)` atomically in DB |
| Twilio signature fails behind proxy | Internal `http://` scheme or `Host` header | Build URL from configured `PublicBaseUrl` + path + query |
| Events dropped during secret rotation | Single signing secret configured | Check `CurrentSigningSecret`, then `PreviousSigningSecret` |
| Sudden SMS billing spike | Unthrottled OTP/SMS endpoint | Apply per-user/IP/prefix rate limits + Twilio Verify |

## Examples Index

See [examples/README.md](examples/README.md) for two standalone, original
MIT-licensed `.NET 8--10` skeletons:

- `examples/stripe_webhook_idempotent/` -- Bounded raw-body reader,
  `EventUtility.ConstructEvent` with secret rotation fallback, pattern-matched
  event dispatch, and idempotency ledger check.
- `examples/twilio_signature_filter/` -- ASP.NET Core `IEndpointFilter`
  validating `X-Twilio-Signature` via `RequestValidator` against canonical
  HTTPS URL and form parameters, failing closed on missing/invalid signatures.

## Conventions

- Use `[+]` for recommended patterns, `[ ]` for trade-offs, and `[-]` for
  anti-patterns.
- Examples are focused integration skeletons, not buildable solutions; never
  run automated tests against live billing or messaging accounts.
- Default HTTP webhook handlers to fail closed (`400`/`401`/`403`) whenever a
  signature header is missing, malformed, or outside replay tolerance.
