# 02. `Microsoft.Extensions.Logging` and Compliance Redaction

Use `Microsoft.Extensions.Logging` (`MEL`) as the universal call-site
abstraction in all `.NET 8--10` libraries and services. Combine compile-time
`[LoggerMessage]` source generation with `Microsoft.Extensions.Compliance.Redaction`
to get zero-allocation disabled paths and policy-enforced PII scrubbing.

## Contents

- [1. Zero-Allocation `[LoggerMessage]` Source Generation](#1-zero-allocation-loggermessage-source-generation)
- [2. `EventId` Allocation and `[LogProperties]`](#2-eventid-allocation-and-logproperties)
- [3. Scopes and Category Filtering](#3-scopes-and-category-filtering)
- [4. Structured Redaction: `ErasingRedactor` and `HmacRedactor`](#4-structured-redaction-erasingredactor-and-hmacredactor)
- [5. Hardened `AddExtendedHttpClientLogging`](#5-hardened-addextendedhttpclientlogging)
- [Checklist](#checklist)

## 1. Zero-Allocation `[LoggerMessage]` Source Generation

Classic `_logger.LogInformation("...", a, b)` boxes value types and allocates
`object[]` arrays on every call -- even when the log level is disabled. The
`[LoggerMessage]` source generator emits an `IsEnabled` guard plus strongly typed
formatting delegates at compile time.

```csharp
using Microsoft.Extensions.Logging;

internal static partial class OrderLogMessages
{
    [LoggerMessage(
        EventId = 1001,
        Level = LogLevel.Information,
        Message = "Order {OrderId} completed in {ElapsedMs} ms")]
    public static partial void OrderCompleted(
        this ILogger logger,
        string orderId,
        double elapsedMs);

    [LoggerMessage(
        EventId = 2001,
        Level = LogLevel.Error,
        Message = "Order {OrderId} failed")]
    public static partial void OrderFailed(
        this ILogger logger,
        string orderId,
        Exception exception);
}
```

Rules for generated methods:
- Group methods inside one `internal static partial class` per bounded context.
- Keep `ILogger` as the first parameter (never `ILogger<T>` when sharing across
  helpers).
- Do not add `Exception` placeholders inside `Message`; pass `Exception` as a
  parameter and the generator attaches it natively.

## 2. `EventId` Allocation and `[LogProperties]`

Assign non-overlapping numeric ranges per subsystem (for example `1000--1999`
orders, `2000--2999` payments, `3000--3999` auth). Event IDs let alert rules
target stable identifiers instead of fragile message text.

For structured DTOs, apply `[LogProperties(OmitReferenceName = true)]` from
`Microsoft.Extensions.Telemetry.Abstractions` so properties emit as flat fields
and obey redaction attributes on individual properties:

```csharp
public sealed record OrderLogContext(
    string OrderId,
    string Region,
    [property: PseudonymousData] string CustomerEmail);
```

## 3. Scopes and Category Filtering

Use `BeginScope` sparingly with small read-only pairs or dictionaries for
cross-cutting IDs (`CorrelationId`, `TenantId`). Set category minimums in
`appsettings.json` so operations can adjust verbosity without redeploying:

```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning",
      "Microsoft.EntityFrameworkCore": "Warning"
    },
    "Console": {
      "FormatterName": "json",
      "FormatterOptions": { "IncludeScopes": true }
    }
  }
}
```

Prefer `ILogger<T>` in constructors so the category name automatically matches
the fully qualified type name.

## 4. Structured Redaction: `ErasingRedactor` and `HmacRedactor`

Never write `value.Contains("secret")` filters. Use
`Microsoft.Extensions.Compliance.Redaction` (`AddRedaction` +
`logging.EnableRedaction()`):

- **`ErasingRedactor`**: Default fallback for sensitive/unclassified fields;
  replaces values with empty string so nothing leaks.
- **`HmacRedactor`**: Deterministic keyed hash with `KeyId` rotation support for
  pseudonymous correlation (for example counting unique users across logs
  without storing emails). `HmacRedactorOptions.Key` must be Base64, at least
  44 characters long, loaded strictly from a secret store, and rotated per
  deployment/region with distinct `KeyId` values.

```csharp
using Microsoft.Extensions.Compliance.Classification;
using Microsoft.Extensions.Compliance.Redaction;

internal static class PrivacyTaxonomy
{
    public static DataClassification Sensitive { get; } = new("App", "Sensitive");
    public static DataClassification Pseudonymous { get; } = new("App", "Pseudonymous");
}

public sealed class SensitiveDataAttribute() : DataClassificationAttribute(PrivacyTaxonomy.Sensitive);
public sealed class PseudonymousDataAttribute() : DataClassificationAttribute(PrivacyTaxonomy.Pseudonymous);
```

Wire `AddRedaction` once at startup and enable redaction on the logging builder:

```csharp
builder.Services.AddRedaction(redaction =>
{
    redaction.SetFallbackRedactor<ErasingRedactor>();
    redaction.SetRedactor<ErasingRedactor>(new DataClassificationSet(PrivacyTaxonomy.Sensitive));
    redaction.SetRedactor<HmacRedactor>(
        options =>
        {
            options.KeyId = keyId;
            options.Key = base64KeyFromSecretStore; // >= 44 Base64 chars; never hardcoded
        },
        new DataClassificationSet(PrivacyTaxonomy.Pseudonymous));
});

builder.Logging.EnableRedaction();
```

## 5. Hardened `AddExtendedHttpClientLogging`

`Microsoft.Extensions.Http.Diagnostics` provides `AddExtendedHttpClientLogging`,
which replaces the default `IHttpClientFactory` logger with a structured,
redaction-aware logger. Always configure explicit route/header/body policies:

- Keep `LogBody = false` in production unless strictly allowlisted and scrubbed.
- Classify `Authorization`, `Cookie`, `Set-Cookie`, and `X-Api-Key` headers as
  `Sensitive` (or omit them from `RequestHeadersDataClasses`).
- Keep `RouteParameterDataClasses` explicit so tenant/user IDs in URLs do not
  leak into logs.

## Checklist

- [+] Use `[LoggerMessage]` source-generated methods with unique `EventId`s.
- [+] Set `ErasingRedactor` as the fallback redactor in `AddRedaction(...)`.
- [+] Load `HmacRedactorOptions.Key` (>= 44 Base64 chars) from a secret store.
- [+] Call `builder.Logging.EnableRedaction()` before emitting classified logs.
- [-] Never enable HTTP client body logging globally in production.
