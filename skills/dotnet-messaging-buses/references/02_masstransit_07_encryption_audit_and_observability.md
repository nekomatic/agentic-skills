# MassTransit Encryption, Audit Trails & OpenTelemetry Observability

## Contents

- [When to Apply](#when-to-apply)
- [1. Payload Encryption & Key Rotation (MassTransit.Newtonsoft)](#1-payload-encryption--key-rotation-masstransitnewtonsoft)
- [2. Message Audit Store & Observer Registration](#2-message-audit-store--observer-registration)
- [3. OpenTelemetry Tracing & Metrics](#3-opentelemetry-tracing--metrics)
- [4. Hardening Diff: Unrotated Keys & Raw PII Audit Logs](#4-hardening-diff-unrotated-keys--raw-pii-audit-logs)
- [Checklist & Source Attribution](#checklist--source-attribution)

## When to Apply

Use this reference when encrypting message bodies on untrusted brokers, capturing structured message audit metadata with `IMessageAuditStore`, or wiring MassTransit traces and metrics into OpenTelemetry.

## 1. Payload Encryption & Key Rotation (MassTransit.Newtonsoft)

In `MassTransit/MassTransit` (`develop @ 42e2867`), the built-in encrypted serializer extensions (`UseEncryption`, `UseEncryptedSerializerV2`, `UseEncryptedSerializerV2WithFallback`) live in `MassTransit.Newtonsoft` (`src/MassTransit.Newtonsoft/Configuration/`). Use `EncryptedFallbackSerializerFactoryV2` / `UseEncryptedSerializerV2WithFallback` with `AesCryptoStreamProviderV2` to rotate symmetric keys with zero downtime: new messages encrypt with the primary key, while in-flight messages encrypted with the previous key still decrypt via the secondary key.

```csharp
using MassTransit;
using MassTransit.Serialization;

var primaryKey = Convert.FromBase64String(builder.Configuration["Messaging:PrimaryKeyBase64"]
    ?? throw new InvalidOperationException("Missing PrimaryKeyBase64."));
var secondaryKey = Convert.FromBase64String(builder.Configuration["Messaging:SecondaryKeyBase64"]
    ?? throw new InvalidOperationException("Missing SecondaryKeyBase64."));

var primaryCrypto = new AesCryptoStreamProviderV2(new ConstantSecureKeyProvider(primaryKey));
var secondaryCrypto = new AesCryptoStreamProviderV2(new ConstantSecureKeyProvider(secondaryKey));

builder.Services.AddMassTransit(x =>
{
    x.AddConsumer<OrderPaidConsumer>();

    x.UsingRabbitMq((context, cfg) =>
    {
        cfg.UseEncryptedSerializerV2WithFallback(primaryCrypto, secondaryCrypto);
        cfg.ConfigureEndpoints(context);
    });
});
```

Load keys from a KMS/vault (Azure Key Vault, AWS KMS, HashiCorp Vault) via a custom `ISecureKeyProvider` rather than committing base64 keys into `appsettings.json`.

## 2. Message Audit Store & Observer Registration

Implement `IMessageAuditStore` and attach it using `ConnectSendAuditObservers` and `ConnectConsumeAuditObserver`. Keep audit records metadata-first (IDs, timestamps, context type, addresses) unless compliance explicitly requires encrypted payload archival.

```csharp
using MassTransit;
using MassTransit.Audit;

internal sealed class MetadataAuditStore(ILogger<MetadataAuditStore> logger) : IMessageAuditStore
{
    public Task StoreMessage<T>(T message, MessageAuditMetadata metadata)
        where T : class
    {
        logger.LogInformation(
            "Audit {ContextType} msg={MessageId} corr={CorrelationId} type={MessageType} dest={Dest}",
            metadata.ContextType,
            metadata.MessageId,
            metadata.CorrelationId,
            metadata.MessageType,
            metadata.DestinationAddress);

        // Persist metadata row asynchronously to append-only audit store
        return Task.CompletedTask;
    }
}

// Attach inside UsingRabbitMq (or bus configuration)
cfg.ConnectSendAuditObservers(auditStore);
cfg.ConnectConsumeAuditObserver(auditStore);
```

## 3. OpenTelemetry Tracing & Metrics

MassTransit emits native `Activity` spans via `DiagnosticHeaders.DefaultListenerName` (`"MassTransit"`) and `System.Diagnostics.Metrics` counters/histograms via `InstrumentationOptions.MeterName` (`"MassTransit"`). No third-party MassTransit OTel shim package is needed.

```csharp
using MassTransit.Logging;
using MassTransit.Monitoring;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

builder.Services.AddOpenTelemetry()
    .WithTracing(tracing => tracing
        .AddAspNetCoreInstrumentation()
        .AddSource(DiagnosticHeaders.DefaultListenerName)
        .AddOtlpExporter())
    .WithMetrics(metrics => metrics
        .AddAspNetCoreInstrumentation()
        .AddMeter(InstrumentationOptions.MeterName)
        .AddOtlpExporter());
```

## 4. Hardening Diff: Unrotated Keys & Raw PII Audit Logs

```csharp
// [-] BAD: hardcoded single key (cannot rotate without breaking in-flight msgs) + logs full message JSON
cfg.UseEncryption(Convert.FromBase64String("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA="));
logger.LogInformation("Audit {Payload}", JsonSerializer.Serialize(message));

// [+] GOOD: KMS-backed primary + fallback keys + metadata-only audit log
cfg.UseEncryptedSerializerV2WithFallback(primaryCrypto, secondaryCrypto);
logger.LogInformation("Audit {ContextType} msg={MessageId} type={MessageType}",
    metadata.ContextType, metadata.MessageId, metadata.MessageType);
```

## Checklist & Source Attribution

- [+] Confirm `MassTransit.Newtonsoft` is referenced when using `UseEncryption` or `UseEncryptedSerializerV2WithFallback`.
- [+] Never hardcode AES keys or commit them to source control; load via `ISecureKeyProvider` backed by a KMS/secret store.
- [+] Always deploy key rotation in two steps: (1) add new key as secondary, (2) swap primary/secondary so all consumers can decrypt both.
- [+] Do not serialize raw message bodies into application logs or unencrypted audit tables.
- [+] Subscribe OpenTelemetry to both `DiagnosticHeaders.DefaultListenerName` (traces) and `InstrumentationOptions.MeterName` (metrics).
- **Upstream basis**: `MassTransit/MassTransit` (`develop @ 42e2867`, Apache-2.0): `src/MassTransit.Newtonsoft/Configuration/EncryptedSerializerConfigurationExtensions.cs`, `SerializerConfigurationExtensions.cs`, `src/MassTransit/Serialization/AesCryptoStreamProviderV2.cs`, `src/MassTransit/Audit/IMessageAuditStore.cs`, `src/MassTransit/Logging/Diagnostics/DiagnosticHeaders.cs`, `src/MassTransit/Monitoring/InstrumentationOptions.cs`, `tests/MassTransit.Tests/Encryption/EncryptedFallbackDeserializerTests.cs`, `tests/MassTransit.Tests/Audit/Audit_Specs.cs`. Verify exact pinned release license before upgrade.
