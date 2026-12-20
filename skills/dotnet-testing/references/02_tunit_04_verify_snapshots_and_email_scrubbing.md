# `Verify` Snapshot Testing and Email Scrubbing

Provenance: Original `.NET 8/9/10` guidance for `Verify` snapshot testing (HTTP payloads, serialized DTOs, Mailpit emails).

## 1. Choosing the Matching `Verify` Package

| Test Runner | Package |
| --- | --- |
| `TUnit` | `Verify.TUnit` |
| `xUnit` / `xUnit v3` | `Verify.Xunit` / `Verify.XunitV3` |
| `NUnit` | `Verify.NUnit` |
| `MSTest` | `Verify.MSTest` |

Always check `*.verified.txt` / `*.verified.json` files into git and add `*.received.*` to `.gitignore`.

## 2. Deterministic Scrubbing for GUIDs, Timestamps, and Secrets

Unscrubbed snapshots fail on every CI run because IDs, clocks, and dynamic ports change. Use `VerifySettings` scrubbers (built-in and targeted regex) to normalize dynamic values predictably.

```csharp
using VerifyTests;

internal static class SnapshotDefaults
{
    public static VerifySettings CreateApiSettings()
    {
        var settings = new VerifySettings();
        settings.ScrubInlineGuids();
        settings.ScrubInlineDateTimes("O");
        settings.ScrubMember("traceId");
        settings.ScrubLinesWithReplace(line =>
            line.Contains("Authorization:", StringComparison.OrdinalIgnoreCase)
                ? "Authorization: [REDACTED]"
                : line);
        return settings;
    }
}
```

Usage with `Verify.TUnit` (or `Verifier.Verify(...)` in `Verify.Xunit`):

```csharp
[Test]
public async Task OrderResponse_MatchesContractSnapshot()
{
    var payload = new
    {
        OrderId = Guid.NewGuid(),
        CreatedAt = DateTimeOffset.UtcNow,
        Currency = "USD",
        Total = 49.95m
    };

    await Verifier.Verify(payload, SnapshotDefaults.CreateApiSettings());
}
```

## 3. Verifying Transactional Emails (Mailpit / SMTP Capture)

1. Point the test host's SMTP settings at a Testcontainers/Aspire `Mailpit` container.
2. Fetch the captured message via Mailpit's HTTP API (`/api/v1/messages`).
3. Snapshot subject, sanitized recipients, and HTML/text body after scrubbing reset tokens, URLs containing dynamic ports, and `Message-Id` headers.

```csharp
settings.ScrubLinesContaining("Message-Id:", "Date:");
settings.ScrubLinesWithReplace(line =>
    System.Text.RegularExpressions.Regex.Replace(
        line,
        @"token=[A-Za-z0-9\-_]+",
        "token={ScrubbedToken}"));
```

## Checklist

- [+] Commit `*.verified.*` and ignore `*.received.*` in `.gitignore`.
- [+] Disable interactive diff launchers in CI (`CI=true` or `DiffEngine_Disabled=true`).
- [+] Scrub tokens, reset links, GUIDs, ports, and timestamps before approving snapshots.
- [-] Never blindly accept snapshot diffs without inspecting the exact contract change.
