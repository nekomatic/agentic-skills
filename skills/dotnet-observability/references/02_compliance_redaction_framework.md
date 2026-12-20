# Compliance Redaction, HTTP Log Scrubbing & Diagnostics Probes (.NET 8--10)

## Contents

- [1. Data Taxonomy, `ErasingRedactor` & `HmacRedactor`](#1-data-taxonomy-erasingredactor--hmacredactor)
- [2. Unit Testing Redaction with `FakeRedactor`](#2-unit-testing-redaction-with-fakeredactor)
- [3. HTTP Logging Allowlists & `IHttpLoggingInterceptor`](#3-http-logging-allowlists--ihttplogginginterceptor)
- [4. `ExceptionSummarization` & Kubernetes TCP Probes](#4-exceptionsummarization--kubernetes-tcp-probes)
- [5. Companion Web Hardening Notes & Checklist](#5-companion-web-hardening-notes--checklist)

## 1. Data Taxonomy, `ErasingRedactor` & `HmacRedactor`

Use `Microsoft.Extensions.Compliance.Redaction` paired with `[LoggerMessage]`
source-generated logging so sensitive attributes are scrubbed or pseudonymized
before reaching any sink.

```csharp
using Microsoft.Extensions.Compliance.Classification;
using Microsoft.Extensions.Compliance.Redaction;
using Microsoft.Extensions.Logging;

internal static class PrivacyTaxonomy
{
    private const string TaxonomyName = "AppPrivacy";
    internal static DataClassification SensitivePii { get; } = new(TaxonomyName, nameof(SensitivePii));
    internal static DataClassification PseudonymousId { get; } = new(TaxonomyName, nameof(PseudonymousId));
}

internal sealed class SensitivePiiAttribute() : DataClassificationAttribute(PrivacyTaxonomy.SensitivePii);
internal sealed class PseudonymousIdAttribute() : DataClassificationAttribute(PrivacyTaxonomy.PseudonymousId);

internal static partial class ComplianceOrderLogs
{
    [LoggerMessage(EventId = 2101, Level = LogLevel.Information, Message = "Order {OrderId} for {Email} / {CustomerId}")]
    internal static partial void OrderAccepted(
        this ILogger logger,
        string orderId,
        [SensitivePii] string email,
        [PseudonymousId] string customerId);
}
```

Load `HmacRedactorOptions.Key` (base64, at least 32 decoded bytes) strictly
from a secret manager or validated configuration without null-forgiving
operators:

```csharp
string hmacKey = builder.Configuration["Redaction:HmacKeyBase64"]
    ?? throw new InvalidOperationException("Missing Redaction:HmacKeyBase64 secret.");

builder.Services.AddRedaction(redaction =>
{
    redaction.SetRedactor<ErasingRedactor>(PrivacyTaxonomy.SensitivePii);
    redaction.SetHmacRedactor(options =>
    {
        options.Key = hmacKey;
        options.KeyId = builder.Configuration.GetValue<int>("Redaction:HmacKeyId");
    }, PrivacyTaxonomy.PseudonymousId);
});
builder.Logging.EnableRedaction();
```

## 2. Unit Testing Redaction with `FakeRedactor`

Use `Microsoft.Extensions.Compliance.Testing` (`SetFakeRedactor` and
`GetFakeRedactionCollector`) in automated tests to confirm every sensitive
`[LoggerMessage]` parameter actually passes through the redaction pipeline and
that raw values never appear in formatted log lines.

## 3. HTTP Logging Allowlists & `IHttpLoggingInterceptor`

- Configure `AddHttpLogging` with explicit low-risk fields (`RequestMethod`,
  `RequestPath`, `ResponseStatusCode`, `Duration`) and `CombineLogs = true`.
- Clear and allowlist `RequestHeaders` / `ResponseHeaders` (never log
  `Authorization`, `Cookie`, or API key headers).
- Keep `RequestBodyLogLimit = 0` and `ResponseBodyLogLimit = 0` in production
  endpoints carrying PII or credentials.
- In `IHttpLoggingInterceptor`, log route templates (`RouteEndpoint.RoutePattern.RawText`)
  rather than raw query strings.

## 4. `ExceptionSummarization` & Kubernetes TCP Probes

- Use `Microsoft.Extensions.Diagnostics.ExceptionSummarization`
  (`AddExceptionSummarizer(b => b.AddHttpProvider())`) to map nested exceptions
  into bounded, low-cardinality `ExceptionType` / `Description` tags instead of
  putting raw `ex.Message` into OpenTelemetry counters.
- Use `Microsoft.Extensions.Diagnostics.Probes` (`AddKubernetesProbes`) to bind
  liveness (`tags: ["live"]`) and readiness checks onto dedicated internal TCP
  ports separated from public ingress.

## 5. Companion Web Hardening Notes & Checklist

- `[+]` Load `HmacRedactorOptions.Key` (>= 32 bytes base64) from a secret manager.
- `[+]` Assert zero plaintext PII via `FakeRedactionCollector` in CI tests.
- `[+]` Never enable `HttpLoggingFields.All` or unbounded body logging in production.
- `[+]` Pair redaction with strict CORS (`WithOrigins`, never `AllowAnyOrigin` + `AllowCredentials`), antiforgery headers for SPA forms, `KnownIPNetworks` before IP safelists, and `SocketsHttpHandler.ConnectCallback` IP pinning for user-influenced outbound URLs.
