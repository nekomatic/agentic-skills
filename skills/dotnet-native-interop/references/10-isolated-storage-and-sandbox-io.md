# Isolated Storage & Sandboxed Per-User Persistence (.NET 8--10)

## Contents

- [Overview & Platform Scope](#overview--platform-scope)
- [1. Isolation Scopes](#1-isolation-scopes)
- [2. Safe Async File & Directory Operations](#2-safe-async-file--directory-operations)
- [3. JSON Settings Store & Quota Checks](#3-json-settings-store--quota-checks)
- [4. Isolated Storage vs Modern Alternatives](#4-isolated-storage-vs-modern-alternatives)
- [5. Security & Hygiene Checklist](#5-security--hygiene-checklist)

## Overview & Platform Scope

`System.IO.IsolatedStorage` provides a runtime-managed virtual file system
partitioned by user, assembly, and optionally application domain. Originally
built for partial-trust hosts, it remains available on `.NET 8--10` for desktop
applications needing user-scoped storage without explicit directory discovery.

Because isolated storage is primarily Windows-focused and offers limited
isolation guarantees on Linux and macOS, prefer
`Environment.SpecialFolder.ApplicationData` (or `LocalApplicationData` for
caches) for greenfield cross-platform applications.

## 1. Isolation Scopes

| Factory Method | Scope | Use Case |
| --- | --- | --- |
| `GetUserStoreForAssembly()` | Per-user, per-assembly | Default for app-local settings |
| `GetUserStoreForApplication()` | Per-user, shared across app assemblies | Shared app configuration |
| `GetUserStoreForDomain()` | Per-user, domain, assembly | Legacy multi-domain hosts |
| `GetMachineStoreForAssembly()` | All users, per-assembly | Elevated machine-wide data only |

## 2. Safe Async File & Directory Operations

Always sanitize relative filenames to prevent path traversal (`..`, rooted
paths, or invalid characters), wrap stores and streams in `using`, and pass
`CancellationToken` through async calls.

```csharp
using System.IO;
using System.IO.IsolatedStorage;

internal sealed class SafeIsolatedFileStore
{
    private static string ValidateFileName(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName) ||
            Path.IsPathRooted(fileName) ||
            fileName.Contains("..", StringComparison.Ordinal) ||
            fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            throw new ArgumentException("File name must be a single safe relative segment.", nameof(fileName));
        }

        return fileName;
    }

    internal async Task WriteTextAsync(string fileName, string content, CancellationToken ct)
    {
        string safeName = ValidateFileName(fileName);
        using IsolatedStorageFile store = IsolatedStorageFile.GetUserStoreForAssembly();
        using IsolatedStorageFileStream stream = new(
            safeName, FileMode.Create, FileAccess.Write, FileShare.None, store);
        await using StreamWriter writer = new(stream);
        await writer.WriteAsync(content.AsMemory(), ct).ConfigureAwait(false);
        await writer.FlushAsync(ct).ConfigureAwait(false);
    }

    internal async Task<string?> ReadTextAsync(string fileName, CancellationToken ct)
    {
        string safeName = ValidateFileName(fileName);
        using IsolatedStorageFile store = IsolatedStorageFile.GetUserStoreForAssembly();
        if (!store.FileExists(safeName))
        {
            return null;
        }

        using IsolatedStorageFileStream stream = new(
            safeName, FileMode.Open, FileAccess.Read, FileShare.Read, store);
        using StreamReader reader = new(stream);
        return await reader.ReadToEndAsync(ct).ConfigureAwait(false);
    }
}
```

When deleting a directory in isolated storage, delete all contained files first
before calling `store.DeleteDirectory(name)`.

## 3. JSON Settings Store & Quota Checks

Monitor `CurrentSize`, `MaximumSize`, and `AvailableFreeSpace`, and catch
`IsolatedStorageException` for quota exhaustion or concurrent access errors.

```csharp
using System.IO;
using System.IO.IsolatedStorage;
using System.Text.Json;

internal sealed record StorageQuotaSnapshot(
    long MaximumBytes,
    long CurrentBytes,
    long AvailableFreeBytes);

internal sealed class IsolatedJsonSettings<T>(string fileName = "settings.json")
    where T : class, new()
{
    internal async Task<T> LoadAsync(CancellationToken ct)
    {
        using IsolatedStorageFile store = IsolatedStorageFile.GetUserStoreForAssembly();
        if (!store.FileExists(fileName))
        {
            return new T();
        }

        using IsolatedStorageFileStream stream = new(
            fileName, FileMode.Open, FileAccess.Read, FileShare.Read, store);
        return await JsonSerializer.DeserializeAsync<T>(stream, cancellationToken: ct)
            .ConfigureAwait(false) ?? new T();
    }

    internal async Task SaveAsync(T settings, CancellationToken ct)
    {
        using IsolatedStorageFile store = IsolatedStorageFile.GetUserStoreForAssembly();
        using IsolatedStorageFileStream stream = new(
            fileName, FileMode.Create, FileAccess.Write, FileShare.None, store);
        await JsonSerializer.SerializeAsync(stream, settings, cancellationToken: ct)
            .ConfigureAwait(false);
    }

    internal static StorageQuotaSnapshot GetQuota()
    {
        using IsolatedStorageFile store = IsolatedStorageFile.GetUserStoreForAssembly();
        return new StorageQuotaSnapshot(
            store.MaximumSize,
            store.CurrentSize,
            store.AvailableFreeSpace);
    }
}
```

For Native AOT apps, pass a source-generated `JsonTypeInfo<T>` overload instead
of reflection-based `JsonSerializer.DeserializeAsync<T>`.

## 4. Isolated Storage vs Modern Alternatives

| Approach | Scope | Platform | Recommended For |
| --- | --- | --- | --- |
| `IsolatedStorageFile` | Per-user/assembly | Windows (primary) | Legacy desktop persistence |
| `SpecialFolder.ApplicationData` | Per-user roaming | Cross-platform | Modern app configuration |
| `SpecialFolder.LocalApplicationData` | Per-user local | Cross-platform | Caches, logs, temp state |
| OS Keystore / DPAPI / Data Protection | Per-user encrypted | Platform-native | Tokens, keys, credentials |

## 5. Security & Hygiene Checklist

- `[-]` Do NOT store plaintext passwords, API tokens, or PII in isolated
  storage; any process running as the same OS user can read the underlying file.
- `[-]` Do NOT skip filename sanitization (traversal or invalid path segments).
- `[+]` Check `FileExists` before opening for read to avoid exception-driven
  control flow.
- `[+]` Handle `IsolatedStorageException` for quota exhaustion and concurrent
  writer collisions.
- `[+]` Dispose `IsolatedStorageFile` and `IsolatedStorageFileStream` promptly.
- `[+]` Prefer `SpecialFolder.ApplicationData` with explicit app subdirectories
  for new cross-platform `.NET 8--10` services and desktop apps.
