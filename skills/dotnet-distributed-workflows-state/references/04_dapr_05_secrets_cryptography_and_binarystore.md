# 05. Secrets, Cryptography, and BinaryStore

## Contents

- [Context and Package Selection](#context-and-package-selection)
- [1. Source-Generated Typed Secret Store](#1-source-generated-typed-secret-store)
- [2. Envelope Encryption with DaprEncryptionClient](#2-envelope-encryption-with-daprencryptionclient)
- [3. Chunked Streaming with Dapr.BinaryStore](#3-chunked-streaming-with-daprbinarystore)
- [4. Bad-to-Good Hardening Diff](#4-bad-to-good-hardening-diff)
- [Checklist](#checklist)
- [Upstream Attribution](#upstream-attribution)

## Context and Package Selection

Use `Dapr.SecretsManagement` (`[SecretStore]`) to bind vault keys at compile time
and cache them cleanly without hardcoding credentials. Use `Dapr.Cryptography`
(`DaprEncryptionClient`) when you want sidecar-managed KMS/envelope encryption
without exposing private keys to app memory. Use `Dapr.BinaryStore`
(`[BinaryStore]`) for chunked streaming of large binary objects.

## 1. Source-Generated Typed Secret Store

```csharp
using Dapr.SecretsManagement;
using Dapr.SecretsManagement.Abstractions;
using Dapr.SecretsManagement.Extensions;

[SecretStore("my-vault")]
public partial interface IServiceSecrets
{
    [Secret("db-connection-string")]
    string DatabaseConnection { get; }

    string ApiKey { get; }
}

// Program.cs wiring:
// builder.Services.AddDaprSecretsManagementClient()
//     .AddServiceSecrets(); // Generated extension from IServiceSecrets

internal sealed class ConnectionFactory(IServiceSecrets secrets, DaprSecretsManagementClient rawClient)
{
    public string GetPrimaryConnectionString() => secrets.DatabaseConnection;

    public async Task<string?> FetchRotatedTokenAsync(string key, CancellationToken ct)
    {
        var values = await rawClient.GetSecretAsync("my-vault", key, cancellationToken: ct);
        return values.TryGetValue(key, out var token) ? token : null;
    }
}
```

## 2. Envelope Encryption with DaprEncryptionClient

Always configure the Dapr client endpoints explicitly when running non-default
ports, and pass a `KeyWrapAlgorithm` supported by the backing vault/component.

```csharp
using System.Text;
using Dapr.Cryptography.Encryption;
using Dapr.Cryptography.Encryption.Extensions;
using Dapr.Cryptography.Encryption.Models;
using Microsoft.Extensions.DependencyInjection;

internal sealed class PayloadProtector(DaprEncryptionClient encryptionClient)
{
    public static void Register(IServiceCollection services)
    {
        services.AddDaprEncryptionClient((_, opt) =>
        {
            opt.UseGrpcEndpoint("http://127.0.0.1:50001");
            opt.UseHttpEndpoint("http://127.0.0.1:3500");
        });
    }

    public async Task<ReadOnlyMemory<byte>> ProtectAsync(string component, string keyName, string plaintext, CancellationToken ct)
    {
        var bytes = Encoding.UTF8.GetBytes(plaintext);
        return await encryptionClient.EncryptAsync(
            component,
            bytes,
            keyName,
            new EncryptionOptions(KeyWrapAlgorithm.Rsa),
            ct);
    }

    public async Task<string> UnprotectAsync(string component, string keyName, ReadOnlyMemory<byte> ciphertext, CancellationToken ct)
    {
        var plaintext = await encryptionClient.DecryptAsync(component, ciphertext, keyName, cancellationToken: ct);
        return Encoding.UTF8.GetString(plaintext.Span);
    }
}
```

## 3. Chunked Streaming with Dapr.BinaryStore

Use `[BinaryStore("name")]` for typed single-object CRUD and direct
`DaprBinaryStoreClient` stream/chunk APIs for large files so payloads do not
buffer entirely into LOH arrays.

```csharp
using Dapr.BinaryStore;
using Dapr.BinaryStore.Extensions;
using Microsoft.Extensions.DependencyInjection;

[BinaryStore("binarystore")]
public partial interface IDocumentStore : IDaprBinaryStoreClient;

internal sealed class DocumentService(IDocumentStore typedStore, DaprBinaryStoreClient rawClient)
{
    public static void Register(IServiceCollection services) =>
        services.AddDaprBinaryStoreClient().WithDocumentStore();

    public Task SaveSmallAsync(string path, ReadOnlyMemory<byte> data, CancellationToken ct) =>
        typedStore.SetBinaryFileAsync(path, data, overwrite: true, cancellationToken: ct);

    public async Task UploadStreamAsync(string path, Stream source, CancellationToken ct) =>
        await rawClient.SetBinaryFileAsync("binarystore", path, source, chunkSize: 16 * 1024, cancellationToken: ct);

    public async Task<long> StreamOutAsync(string path, Stream destination, CancellationToken ct)
    {
        long total = 0;
        await foreach (var chunk in rawClient.GetBinaryFileChunksAsync("binarystore", path, cancellationToken: ct))
        {
            await destination.WriteAsync(chunk, ct);
            total += chunk.Length;
        }
        return total;
    }
}
```

## 4. Bad-to-Good Hardening Diff

```csharp
// BAD: exposes raw secrets over an unauthenticated HTTP endpoint.
app.MapGet("/secrets/{store}/{key}", async (string store, string key, DaprSecretsManagementClient c, CancellationToken ct) =>
    Results.Ok(await c.GetSecretAsync(store, key, cancellationToken: ct)));

// GOOD: never serialize secrets in HTTP responses; consume typed IServiceSecrets inside server DI only.
app.MapGet("/health/config", (IServiceSecrets secrets) =>
    string.IsNullOrWhiteSpace(secrets.DatabaseConnection) ? Results.StatusCode(500) : Results.Ok(new { Configured = true }));
```

## Checklist

- [+] Never expose `GetSecretAsync` or `GetBulkSecretAsync` directly through public HTTP endpoints.
- [+] Use `[SecretStore]` + `[Secret]` for strongly typed startup secrets and avoid logging secret values.
- [+] Prefer `DaprEncryptionClient` stream/chunk APIs for large blobs instead of base64-encoding into state stores.
- [+] Use `SetBinaryFileAsync(stream, chunkSize:...)` and `GetBinaryFileChunksAsync` to avoid large heap allocations.
- [+] Note upstream `CS0618` obsolescence markers on older `Dapr.Cryptography` APIs before pinning package versions.

## Upstream Attribution

Patterns verified statically against `dapr/dotnet-sdk` (`master @ b1b4e5c`, Apache-2.0):
`examples/SecretManagement/SecretManagementSample/IMyVaultSecrets.cs`,
`examples/SecretManagement/SecretManagementSample/Program.cs`,
`examples/Cryptography/Program.cs`,
`examples/Cryptography/Examples/EncryptDecryptStringExample.cs`,
`examples/BinaryStore/BinaryStoreExample/IDocumentStore.cs`, and
`examples/BinaryStore/BinaryStoreExample/Program.cs`.
