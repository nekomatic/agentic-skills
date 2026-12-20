using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using Microsoft.IdentityModel.Tokens;

namespace SecurityExamples.MtlsX509;

internal static class CertificateLoaderHelper
{
    private const string ClientAuthEkuOid = "1.3.6.1.5.5.7.3.2";

    public static X509Certificate2 LoadPfxFromEnv(string path, string passwordEnvVar)
    {
        var password = Environment.GetEnvironmentVariable(passwordEnvVar)
            ?? throw new InvalidOperationException($"Missing environment variable: {passwordEnvVar}");

#if NET9_0_OR_GREATER
        return X509CertificateLoader.LoadPkcs12FromFile(
            path,
            password,
            X509KeyStorageFlags.EphemeralKeySet);
#else
        return new X509Certificate2(path, password, X509KeyStorageFlags.EphemeralKeySet);
#endif
    }

    public static X509Certificate2? TryParseForwardedCertHeader(string headerValue)
    {
        if (string.IsNullOrWhiteSpace(headerValue))
        {
            return null;
        }

        try
        {
            var raw = Convert.FromBase64String(headerValue);
#if NET9_0_OR_GREATER
            return X509CertificateLoader.LoadCertificate(raw);
#else
            return new X509Certificate2(raw);
#endif
        }
        catch (Exception ex) when (ex is FormatException or CryptographicException)
        {
            return null;
        }
    }

    public static bool VerifyDeviceChain(
        X509Certificate2 deviceLeaf,
        X509Certificate2 rootCa,
        X509Certificate2Collection intermediates)
    {
        using var chain = new X509Chain();
        chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
        chain.ChainPolicy.CustomTrustStore.Add(rootCa);
        chain.ChainPolicy.ExtraStore.AddRange(intermediates);
        chain.ChainPolicy.RevocationMode = X509RevocationMode.Online;
        chain.ChainPolicy.RevocationFlag = X509RevocationFlag.ExcludeRoot;
        chain.ChainPolicy.ApplicationPolicy.Add(new Oid(ClientAuthEkuOid));
        return chain.Build(deviceLeaf);
    }

    public static bool MatchesCnfThumbprint(X509Certificate2 clientCert, string? cnfClaimJson)
    {
        if (string.IsNullOrEmpty(cnfClaimJson))
        {
            return false;
        }

        using var doc = JsonDocument.Parse(cnfClaimJson);
        if (!doc.RootElement.TryGetProperty("x5t#S256", out var x5tProp))
        {
            return false;
        }

        var expected = x5tProp.GetString();
        if (string.IsNullOrEmpty(expected))
        {
            return false;
        }

        var actual = Base64UrlEncoder.Encode(SHA256.HashData(clientCert.RawData));
        var actualBytes = Encoding.ASCII.GetBytes(actual);
        var expectedBytes = Encoding.ASCII.GetBytes(expected);

        return actualBytes.Length == expectedBytes.Length &&
               CryptographicOperations.FixedTimeEquals(actualBytes, expectedBytes);
    }
}
