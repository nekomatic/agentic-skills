# Examples

Original MIT-licensed `.NET 8--10` integration skeletons for Stripe and Twilio
webhooks. These folders are focused source subsets (not buildable solutions)
and contain zero binaries or build outputs.

| Folder | Pairs With Reference | Key Patterns |
| --- | --- | --- |
| `stripe_webhook_idempotent/` | `01`, `03` | Bounded raw-body reader, `EventUtility.ConstructEvent` with rolling dual-secret rotation, pattern-matched dispatch, idempotency ledger |
| `twilio_signature_filter/` | `02`, `03` | ASP.NET Core `IEndpointFilter` checking `X-Twilio-Signature` via `RequestValidator` over canonical configured HTTPS URL |

All examples use `internal sealed` defaults, explicit `CancellationToken` flow,
zero `null!`/`default!`/`!.` suppressions, and target `net8.0;net9.0;net10.0`.
