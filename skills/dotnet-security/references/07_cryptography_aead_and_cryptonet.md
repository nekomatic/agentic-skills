# 07. Native AEAD Cryptography & CryptoNet (.NET 8--10)

## Contents

- [1. Primitive Selection Matrix](#1-primitive-selection-matrix)
- [2. Native `AesGcm` Envelope Encryption (Preferred)](#2-native-aesgcm-envelope-encryption-preferred)
- [3. Asymmetric `RSA` (OAEP-SHA256) & `ECDsa` (P-256)](#3-asymmetric-rsa-oaep-sha256--ecdsa-p-256)
- [4. `.NET 10` Post-Quantum `MLDsa` Feature Gate](#4-net-10-post-quantum-mldsa-feature-gate)
- [5. CryptoNet Wrapper Patterns & Caveats](#5-cryptonet-wrapper-patterns--caveats)
- [6. Hardening Checklist](#6-hardening-checklist)

## 1. Primitive Selection Matrix

| Use Case | Preferred `.NET 8--10` Primitive | Key Rule |
| --- | --- | --- |
| Bulk data / DB column encryption | `AesGcm` (256-bit key, 96-bit random nonce, 128-bit tag) | Never reuse `(key, nonce)`; bind tenant/column in AAD |
| Cross-platform software AEAD | `ChaCha20Poly1305` (256-bit key, 96-bit nonce) | Good on CPUs lacking AES-NI hardware acceleration |
| Key wrapping / small secrets | `RSA` (>= 2048-bit, `RSAEncryptionPadding.OaepSHA256`) | Never PKCS#1 v1.5 for new encryption |
| Digital signatures / JWTs | `ECDsa` (`nistP256`, SHA-256) or RSA-PSS | Use `ES256` for compact proofs and faster signing |
| Key derivation from entropy | `HKDF.DeriveKey` (SHA-256) | Not for passwords (use `PasswordHasher`/Argon2id) |
| App tokens / cookies | `IDataProtector` / `ITimeLimitedDataProtector` | Built-in rotation and purpose chaining |
| High-level wrapper library | `CryptoNet` (`CryptoNetLib`) | Verify pinned license/maintenance; see caveats below |

## 2. Native `AesGcm` Envelope Encryption (Preferred)

Generate a fresh 32-byte data-encryption key (DEK) or wrap per-version keys via
KMS/Key Vault. Store `[keyVersion][12B nonce][16B tag][ciphertext]`, bind
immutable context (such as `tenantId|recordId`) as Associated Authenticated
Data (AAD), and wipe transient DEK buffers with
`CryptographicOperations.ZeroMemory` in `finally`.

```csharp
internal sealed class AesGcmBox
{
    public const int NonceSize = 12;
    public const int TagSize = 16;

    public static byte[] Encrypt(
        ReadOnlySpan<byte> key,
        ReadOnlySpan<byte> plaintext,
        ReadOnlySpan<byte> associatedData,
        byte keyVersion)
    {
        var output = new byte[1 + NonceSize + TagSize + plaintext.Length];
        output[0] = keyVersion;
        var nonce = output.AsSpan(1, NonceSize);
        var tag = output.AsSpan(1 + NonceSize, TagSize);
        var ciphertext = output.AsSpan(1 + NonceSize + TagSize);

        RandomNumberGenerator.Fill(nonce);
        using var aes = new AesGcm(key, TagSize);
        aes.Encrypt(nonce, plaintext, ciphertext, tag, associatedData);
        return output;
    }

    public static byte[] Decrypt(
        ReadOnlySpan<byte> key,
        ReadOnlySpan<byte> envelope,
        ReadOnlySpan<byte> associatedData)
    {
        if (envelope.Length < 1 + NonceSize + TagSize)
        {
            throw new CryptographicException("Envelope payload is truncated.");
        }

        var nonce = envelope.Slice(1, NonceSize);
        var tag = envelope.Slice(1 + NonceSize, TagSize);
        var ciphertext = envelope.Slice(1 + NonceSize + TagSize);
        var plaintext = new byte[ciphertext.Length];

        using var aes = new AesGcm(key, TagSize);
        aes.Decrypt(nonce, ciphertext, tag, plaintext, associatedData);
        return plaintext;
    }
}
```

Do not roll raw AES-CBC without an HMAC (vulnerable to padding-oracle attacks)
and never ignore `AuthenticationTagMismatchException` /
`CryptographicException`.

## 3. Asymmetric `RSA` (OAEP-SHA256) & `ECDsa` (P-256)

RSA encrypts only payloads smaller than its modulus minus padding overhead
(~190 bytes for 2048-bit OAEP-SHA256). Always use envelope encryption (encrypt
bulk payloads with `AesGcm`, wrap only the 32-byte DEK with RSA/KMS).

```csharp
public static byte[] WrapKey(byte[] dek, RSA publicKey) =>
    publicKey.Encrypt(dek, RSAEncryptionPadding.OaepSHA256);

public static byte[] UnwrapKey(byte[] wrappedDek, RSA privateKey) =>
    privateKey.Decrypt(wrappedDek, RSAEncryptionPadding.OaepSHA256);
```

Keep RSA key sizes >= 2048 bits (3072+ for long-lived roots). Prefer `ECDsa`
with `ECCurve.NamedCurves.nistP256` for signatures and DPoP proofs.

## 4. `.NET 10` Post-Quantum `MLDsa` Feature Gate

On `.NET 10`, `MLDsa` is marked experimental (`SYSLIB5006`) and depends on
underlying OS cryptographic provider support. Feature-gate every usage on
`MLDsa.IsSupported` and maintain classical `ES256`/`RS256` fallback until
every relying party supports PQC JWKS verification.

```csharp
#if NET10_0_OR_GREATER
#pragma warning disable SYSLIB5006
bool supportsMlDsa = MLDsa.IsSupported;
#pragma warning restore SYSLIB5006
#else
bool supportsMlDsa = false;
#endif
```

## 5. CryptoNet Wrapper Patterns & Caveats

`CryptoNet` (`CryptoNetLib`) provides a compact DI-friendly wrapper over RSA,
symmetric AES, and X.509 certificate encryption for teams migrating existing
codebases.

| Feature | RSA (Asymmetric) | AES (Symmetric) | X.509 Certificate |
| --- | --- | --- | --- |
| Key management | Public/private pair | Single shared secret | PKI / cert store |
| Max direct size | Small (~200 bytes for 2048-bit) | Large / bulk | Small (same as RSA) |
| Key distribution | Public key safe to share | Key must stay secret | Managed via CA/store |

When maintaining `CryptoNet` behind DI:
- Wrap `CryptoNet` behind an `IEncryptionService` interface and keep concrete
  implementations `internal sealed`.
- Load public/private keys and X.509 certificates from Key Vault or the OS
  store via `X509CertificateLoader` (`.NET 9+`) with zero null-forgiving `!`
  operators or hardcoded PFX passwords.
- Catch `CryptographicException` cleanly on decrypt rather than returning
  partial or corrupted bytes.
- Separate key pairs per environment (Dev, Staging, Prod) and version keys
  for rotation.
- **Architectural caveat**: verify CryptoNet's pinned NuGet version, license,
  and whether its symmetric mode provides authenticated encryption (AEAD)
  before adopting it in greenfield code. Prefer native `AesGcm` or
  `IDataProtector` when building new systems.

```csharp
internal interface IEncryptionService
{
    string Encrypt(string plainText);
    bool TryDecrypt(string cipherTextBase64, out string? plainText);
}

internal sealed class CryptoNetRsaService(string publicKey, string privateKey) : IEncryptionService
{
    public string Encrypt(string plainText)
    {
        var encryptor = new CryptoNet(publicKey);
        var encrypted = encryptor.EncryptFromBytes(Encoding.UTF8.GetBytes(plainText));
        return Convert.ToBase64String(encrypted);
    }

    public bool TryDecrypt(string cipherTextBase64, out string? plainText)
    {
        try
        {
            var decryptor = new CryptoNet(privateKey);
            var decrypted = decryptor.DecryptToBytes(Convert.FromBase64String(cipherTextBase64));
            plainText = Encoding.UTF8.GetString(decrypted);
            return true;
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException)
        {
            plainText = null;
            return false;
        }
    }
}
```

## 6. Hardening Checklist

- `[ ]` New bulk encryption uses `AesGcm` / `ChaCha20Poly1305` (or `IDataProtector`) with unique CSPRNG nonces and AAD binding.
- `[ ]` RSA encryption uses >= 2048-bit keys and `RSAEncryptionPadding.OaepSHA256`.
- `[ ]` Envelopes include a `keyVersion` byte for zero-downtime key rotation.
- `[ ]` Transient raw key buffers are cleared with `CryptographicOperations.ZeroMemory` in `finally`.
- `[ ]` Never log ciphertext together with its decryption key.
- `[ ]` Experimental `MLDsa` (`SYSLIB5006`) is gated on `MLDsa.IsSupported` with classical fallback.
