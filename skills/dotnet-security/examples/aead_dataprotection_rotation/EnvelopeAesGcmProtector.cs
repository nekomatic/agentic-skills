using System.Collections.Frozen;
using System.Security.Cryptography;

namespace SecurityExamples.AeadDataProtection;

internal sealed record EncryptedEnvelope
{
    public required byte KeyVersion { get; init; }
    public required byte[] Payload { get; init; }
}

// Versioned native AesGcm envelope protector supporting dual-key zero-downtime rotation.
internal sealed class EnvelopeAesGcmProtector(
    byte activeKeyVersion,
    IReadOnlyDictionary<byte, byte[]> keysByVersion)
{
    public const int NonceSize = 12;
    public const int TagSize = 16;

    private readonly FrozenDictionary<byte, byte[]> _keys = keysByVersion.ToFrozenDictionary();

    public EncryptedEnvelope Encrypt(ReadOnlySpan<byte> plaintext, ReadOnlySpan<byte> associatedData)
    {
        if (!_keys.TryGetValue(activeKeyVersion, out var key) || key.Length != 32)
        {
            throw new InvalidOperationException($"Active AES-256 key version {activeKeyVersion} is missing.");
        }

        byte[] keyCopy = new byte[key.Length];
        try
        {
            key.CopyTo(keyCopy, 0);
            var buffer = new byte[1 + NonceSize + TagSize + plaintext.Length];
            buffer[0] = activeKeyVersion;

            var nonce = buffer.AsSpan(1, NonceSize);
            var tag = buffer.AsSpan(1 + NonceSize, TagSize);
            var ciphertext = buffer.AsSpan(1 + NonceSize + TagSize);

            RandomNumberGenerator.Fill(nonce);
            using var aes = new AesGcm(keyCopy, TagSize);
            aes.Encrypt(nonce, plaintext, ciphertext, tag, associatedData);

            return new EncryptedEnvelope { KeyVersion = activeKeyVersion, Payload = buffer };
        }
        finally
        {
            CryptographicOperations.ZeroMemory(keyCopy);
        }
    }

    public bool TryDecrypt(
        ReadOnlySpan<byte> envelope,
        ReadOnlySpan<byte> associatedData,
        out byte[] plaintext)
    {
        if (envelope.Length < 1 + NonceSize + TagSize)
        {
            plaintext = [];
            return false;
        }

        var version = envelope[0];
        if (!_keys.TryGetValue(version, out var key) || key.Length != 32)
        {
            plaintext = [];
            return false;
        }

        byte[] keyCopy = new byte[key.Length];
        try
        {
            key.CopyTo(keyCopy, 0);
            var nonce = envelope.Slice(1, NonceSize);
            var tag = envelope.Slice(1 + NonceSize, TagSize);
            var ciphertext = envelope.Slice(1 + NonceSize + TagSize);
            var output = new byte[ciphertext.Length];

            using var aes = new AesGcm(keyCopy, TagSize);
            aes.Decrypt(nonce, ciphertext, tag, output, associatedData);
            plaintext = output;
            return true;
        }
        catch (CryptographicException)
        {
            plaintext = [];
            return false;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(keyCopy);
        }
    }
}
