using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;

namespace SecurityExamples.AeadDataProtection;

internal sealed class TenantTokenProtector(IDataProtectionProvider provider)
{
    private readonly IDataProtector _inviteRoot = provider.CreateProtector("App.Invites", "v1");
    private readonly ITimeLimitedDataProtector _resetProtector = provider
        .CreateProtector("App.PasswordReset", "v1")
        .ToTimeLimitedDataProtector();

    public string ProtectInvite(string tenantId, string rawPayload) =>
        _inviteRoot.CreateProtector($"tenant:{tenantId}").Protect(rawPayload);

    public bool TryUnprotectInvite(string tenantId, string protectedPayload, out string? plaintext)
    {
        try
        {
            plaintext = _inviteRoot.CreateProtector($"tenant:{tenantId}").Unprotect(protectedPayload);
            return true;
        }
        catch (CryptographicException)
        {
            plaintext = null;
            return false;
        }
    }

    public string ProtectResetToken(string userId, TimeSpan lifetime) =>
        _resetProtector.Protect(userId, lifetime);

    public bool TryUnprotectResetToken(string token, out string? userId)
    {
        try
        {
            userId = _resetProtector.Unprotect(token, out _);
            return true;
        }
        catch (CryptographicException)
        {
            userId = null;
            return false;
        }
    }

    public static bool FixedTimeEquals(ReadOnlySpan<byte> expected, ReadOnlySpan<byte> actual) =>
        expected.Length == actual.Length &&
        CryptographicOperations.FixedTimeEquals(expected, actual);
}

internal sealed record AccountIdentity(string UserId);

internal sealed record PasswordVerifyOutcome(bool IsValid, string? UpgradedHash);

internal sealed class AccountPasswordService(IPasswordHasher<AccountIdentity> hasher)
{
    public string Hash(AccountIdentity account, string password) =>
        hasher.HashPassword(account, password);

    public PasswordVerifyOutcome Verify(AccountIdentity account, string storedHash, string password)
    {
        var result = hasher.VerifyHashedPassword(account, storedHash, password);
        return result switch
        {
            PasswordVerificationResult.Success => new PasswordVerifyOutcome(true, null),
            PasswordVerificationResult.SuccessRehashNeeded =>
                new PasswordVerifyOutcome(true, hasher.HashPassword(account, password)),
            _ => new PasswordVerifyOutcome(false, null)
        };
    }
}
