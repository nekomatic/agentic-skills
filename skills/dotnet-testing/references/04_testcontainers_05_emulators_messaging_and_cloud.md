# Cloud, Messaging, and Observability Emulators

Provenance: `testcontainers/testcontainers-dotnet` (`149eea7`, MIT): `tests/Testcontainers.Azurite.Tests/`, `AwsEmulator.Tests/`, `ActiveMq.Tests/`, `AspireDashboard.Tests/`.

## 1. Azure Storage Emulator (Azurite)

Use `Testcontainers.Azurite` to test Blob/Queue/Table code without hitting live Azure subscriptions.

```csharp
using Azure.Storage.Blobs;
using Testcontainers.Azurite;

public sealed class BlobStorageFixture : IAsyncLifetime
{
    private readonly AzuriteContainer _azurite =
        new AzuriteBuilder("mcr.microsoft.com/azure-storage/azurite:3.33.0").Build();

    private BlobServiceClient? _client;
    public BlobServiceClient Client =>
        _client ?? throw new InvalidOperationException("Azurite fixture not initialized.");

    public async Task InitializeAsync()
    {
        await _azurite.StartAsync().ConfigureAwait(false);
        _client = new BlobServiceClient(_azurite.GetConnectionString());
    }

    public Task DisposeAsync() => _azurite.DisposeAsync().AsTask();
}
```

## 2. ActiveMQ Artemis / Messaging Broker Fixture

Test JMS/AMQP/STOMP consumer reconnects, dead-letter routing, and header propagation against a real broker container.

```csharp
using Testcontainers.ActiveMq;

public sealed class ActiveMqFixture : IAsyncLifetime
{
    private readonly ActiveMqContainer _broker =
        new ActiveMqBuilder("apache/activemq-artemis:2.38.0-alpine")
            .WithUsername("test")
            .WithPassword(Guid.NewGuid().ToString("N"))
            .Build();

    public string ConnectionString => _broker.GetConnectionString();

    public Task InitializeAsync() => _broker.StartAsync();
    public Task DisposeAsync() => _broker.DisposeAsync().AsTask();
}
```

## 3. Emulator Module Selection Table

| Scenario | Testcontainers Module | Notes |
| --- | --- | --- |
| Azure Blob/Queue/Table | `Testcontainers.Azurite` | Supports `GetConnectionString` |
| AWS S3/SQS/DynamoDB emulation | `Testcontainers.AwsEmulator` / LocalStack | Pin exact emulator image tag |
| ActiveMQ / Artemis | `Testcontainers.ActiveMq` | Real broker ack/DLQ semantics |
| OTLP trace/log visual inspection | `Testcontainers.AspireDashboard` | Local/CI diagnostics only; never expose publicly |
| Analytical SQL workloads | `Testcontainers.ClickHouse` | Avoids SQLite dialect drift |
| Distributed SQL / serializable tx | `Testcontainers.CockroachDb` | Verifies real retryable serialization errors |

## 4. Cleanup and Isolation Rules

- [+] Generate ephemeral passwords per test run instead of static credentials.
- [+] Use unique bucket/queue/container names (`Guid.NewGuid:N`) when sharing a single emulator fixture across parallel tests.
- [+] Keep `AspireDashboard` containers strictly for local debugging or ephemeral CI artifacts.
- [-] Never run integration tests against shared staging cloud buckets or queues.
