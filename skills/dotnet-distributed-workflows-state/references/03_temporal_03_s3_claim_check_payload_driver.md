# S3 Claim Check Payload Driver & Encryption Codecs

## Context

Temporal event histories are designed for small orchestration metadata, not multi-megabyte blobs or plaintext secrets. `temporalio/sdk-dotnet` (`main @ 90a14d2`, MIT) provides `S3StorageDriver` (`src/Temporalio.Extensions.Aws.S3Driver/S3StorageDriver.cs`, **experimental**) implementing content-addressed (SHA-256) Claim Check offloading to Amazon S3, alongside `IPayloadCodec` for client-side envelope encryption.

## 1. Configuring `S3StorageDriver` Claim Check

`S3StorageDriver` hashes serialized payload bytes with SHA-256 so identical payloads upload once per execution, enforces a configurable `MaxPayloadSize` (default `50 MB`), and stores only a lightweight claim reference (`bucket`, `key`, `hash_algorithm`, `hash_value`) in Temporal history.

```csharp
using Amazon.S3;
using Temporalio.Client;
using Temporalio.Converters;
using Temporalio.Extensions.Aws.S3Driver;
using Temporalio.Extensions.Aws.S3Driver.AwsSdk;

public static class ClaimCheckClientFactory
{
    public static async Task<TemporalClient> ConnectWithS3ClaimCheckAsync(
        string targetHost,
        string bucketName,
        CancellationToken ct)
    {
        var s3Client = new AmazonS3Client(); // Uses IAM role / ambient credential chain
        var storageClient = new AwsSdkS3StorageDriverClient(s3Client);

        var s3Driver = new S3StorageDriver(storageClient, bucketName)
        {
            // Name written into history claims; change only if running multiple distinct drivers:
            Name = S3StorageDriver.DriverType
        };

        var dataConverter = DataConverter.Default with
        {
            PayloadCodec = null // Chain an encrypting IPayloadCodec here if payloads carry PII!
        };

        return await TemporalClient.ConnectAsync(new TemporalClientConnectOptions(targetHost)
        {
            DataConverter = dataConverter,
            // Wire storage driver via Experimental/ExternalStorage API matching pinned SDK version:
            // ExternalStorage = new ExternalStorage([s3Driver])
        });
    }
}
```

> **Note**: Upstream marks `S3StorageDriver` as **experimental**. Verify exact `ExternalStorage` option names and namespace when upgrading `Temporalio.Extensions.Aws.S3Driver`. Pair with S3 bucket lifecycle policies and server-side KMS encryption (SSE-KMS) so orphaned claims expire safely after workflow retention ends.

## 2. Client-Side `IPayloadCodec` Envelope Pattern

For PII, financial records, or sensitive tokens that **must** flow through workflows, implement `IPayloadCodec` with AEAD encryption (`AesGcm`) so Temporal Server only ever sees ciphertext and a key ID metadata tag.

```csharp
using System.Security.Cryptography;
using Google.Protobuf;
using Temporalio.Api.Common.V1;
using Temporalio.Converters;

internal sealed class AesGcmPayloadCodec(byte[] key, string keyId) : IPayloadCodec
{
    private const string EncodingValue = "binary/encrypted";
    private const int NonceSize = 12;
    private const int TagSize = 16;

    public Task<IReadOnlyCollection<Payload>> EncodeAsync(IReadOnlyCollection<Payload> payloads) =>
        Task.FromResult<IReadOnlyCollection<Payload>>(payloads.Select(EncryptOne).ToList());

    public Task<IReadOnlyCollection<Payload>> DecodeAsync(IReadOnlyCollection<Payload> payloads) =>
        Task.FromResult<IReadOnlyCollection<Payload>>(payloads.Select(DecryptOne).ToList());

    private Payload EncryptOne(Payload plain)
    {
        var plaintext = plain.ToByteArray();
        var blob = new byte[NonceSize + TagSize + plaintext.Length];
        var nonce = blob.AsSpan(0, NonceSize);
        var tag = blob.AsSpan(NonceSize, TagSize);
        var cipher = blob.AsSpan(NonceSize + TagSize);

        RandomNumberGenerator.Fill(nonce);
        using var aes = new AesGcm(key, TagSize);
        aes.Encrypt(nonce, plaintext, cipher, tag);

        return new Payload
        {
            Metadata =
            {
                ["encoding"] = ByteString.CopyFromUtf8(EncodingValue),
                ["encryption-key-id"] = ByteString.CopyFromUtf8(keyId)
            },
            Data = ByteString.CopyFrom(blob)
        };
    }

    private Payload DecryptOne(Payload encoded)
    {
        if (encoded.Metadata.TryGetValue("encoding", out var enc) && enc.ToStringUtf8() != EncodingValue)
            return encoded;

        var blob = encoded.Data.ToByteArray();
        if (blob.Length < NonceSize + TagSize)
            throw new CryptographicException("Encrypted payload truncated.");

        var plain = new byte[blob.Length - NonceSize - TagSize];
        using var aes = new AesGcm(key, TagSize);
        aes.Decrypt(blob.AsSpan(0, NonceSize), blob.AsSpan(NonceSize + TagSize), blob.AsSpan(NonceSize, TagSize), plain);
        return Payload.Parser.ParseFrom(plain);
    }
}
```

## Checklist

- `[+]` Pass only object keys / claim IDs or encrypted payloads -- keep Temporal histories small and free of plaintext PII.
- `[+]` Store AEAD keys in KMS/Key Vault/Secrets Manager and rotate by embedding `encryption-key-id` metadata for multi-key decryption during rotation.
- `[-]` Do not hardcode static `AesGcm` keys in source code or `appsettings.json`.
