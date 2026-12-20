# Webhook Replay Protection, Rotation & Hardening (.NET 8--10)

## Contents

- [1. Raw-Body Caps & Timing-Safe Verification](#1-raw-body-caps--timing-safe-verification)
- [2. Idempotency Ledger & Replay Defense](#2-idempotency-ledger--replay-defense)
- [3. Zero-Downtime Secret Rotation](#3-zero-downtime-secret-rotation)
- [4. Bad-to-Good Hardening Diffs](#4-bad-to-good-hardening-diffs)

## 1. Raw-Body Caps & Timing-Safe Verification

- Bound webhook body reads (e.g., `256 KiB`) before buffering into memory.
- For custom HMAC webhooks outside official SDK helpers, compare digests with
  `CryptographicOperations.FixedTimeEquals` -- never `==`.
- Reject webhooks whose signed timestamp drifts outside your replay window
  (commonly `<= 300` seconds).

## 2. Idempotency Ledger & Replay Defense

Persist `(Provider, EventId, ReceivedAtUtc)` with a **unique constraint** in
your database inside the same transaction that updates domain state:

1. Verify cryptographic signature + timestamp tolerance first.
2. Insert `(provider, eventId)` into the inbox/ledger table.
3. On unique-constraint collision, return `200 OK` immediately (idempotent
   no-op) so the provider stops retrying.
4. Apply state transition and commit atomically; return `200 OK` only after
   durable persistence (or enqueue into an outbox/queue).

## 3. Zero-Downtime Secret Rotation

Support an ordered list of active secrets (`CurrentSecret`, optional
`PreviousSecret`):

- Try verifying with `CurrentSecret` first.
- If signature verification fails and `PreviousSecret` is non-empty, verify
  against `PreviousSecret` and increment a telemetry counter so you know when
  legacy callers have drained.
- Remove `PreviousSecret` once rotation grace period ends.

## 4. Bad-to-Good Hardening Diffs

```diff
- // [-] Unchecked webhook, null-forgiving cast, no replay/idempotency check
- var intent = stripeEvent.Data.Object as PaymentIntent;
- await _orders.MarkPaidAsync(intent!.Metadata["order_id"]);
+ // [+] Signature verified first, pattern match, persistent idempotency guard
+ if (stripeEvent.Data.Object is PaymentIntent intent &&
+     intent.Metadata.TryGetValue("order_id", out string? orderId) &&
+     await _ledger.TryBeginAsync("stripe", stripeEvent.Id, ct))
+ {
+     await _orders.MarkPaidAsync(orderId, intent.Id, ct);
+ }
```

```diff
- // [-] Trusts unvalidated Host header when verifying Twilio webhook URL
- var url = $"{req.Scheme}://{req.Host}{req.Path}";
+ // [+] Uses configured canonical HTTPS public origin
+ var url = $"{options.PublicBaseUrl.TrimEnd('/')}{req.Path}{req.QueryString}";
```
