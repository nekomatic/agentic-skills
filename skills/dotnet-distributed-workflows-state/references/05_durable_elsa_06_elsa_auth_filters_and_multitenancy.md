# Elsa Auth Filters, Header Redaction & Multitenancy Isolation

## Context

When hosting Elsa Workflows in multi-tenant SaaS or enterprise back-offices, two subtle security traps appear in the upstream workbench (`extensions/samples/workbench/Elsa.Server.Web/`):
1. `Filters/HttpRequestAuthenticationHeaderFilter.cs` masks `Authorization` with `new string('*', contextValue.Length)` -- **leaking the secret's exact length** into execution logs!
2. `Extensions/MultitenantConnectionStringServiceProviderExtensions.cs` falls back to `defaultConnectionString` when a tenant connection string is missing -- risking **cross-tenant data bleed** if strict isolation is required.

## 1. Constant-Length Secret Redaction Filter

Replace variable-length masking with a fixed-length marker so neither the header value nor its length leaks into Elsa activity execution logs or persisted state.

```csharp
using Elsa.Http;
using Elsa.Workflows;

internal sealed class ConstantMaskAuthHeaderFilter : ActivityStateFilterBase
{
    private const string RedactedMarker = "***REDACTED***";

    private static readonly HashSet<string> SensitiveInputs = new(StringComparer.OrdinalIgnoreCase)
    {
        nameof(SendHttpRequestBase.Authorization),
        "ApiKey",
        "ClientSecret",
        "Cookie"
    };

    protected override ActivityStateFilterResult OnExecute(ActivityStateFilterContext context)
    {
        if (context.ActivityExecutionContext.Activity is not SendHttpRequestBase)
            return ActivityStateFilterResult.Pass();

        if (!SensitiveInputs.Contains(context.InputDescriptor.Name))
            return ActivityStateFilterResult.Pass();

        return context.Value.GetString() is null
            ? ActivityStateFilterResult.Pass()
            : Filtered(RedactedMarker);
    }
}
```

## 2. Fail-Closed Multitenant Connection String Resolution

In strict SaaS isolation modes, **never** silently fall back to a shared default database when a tenant is missing or unconfigured. Throw immediately so requests fail closed instead of querying another tenant's database.

```csharp
using Elsa.Common.Multitenancy;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

internal static class StrictTenantConnectionExtensions
{
    public static string GetRequiredTenantConnectionString(
        this IServiceProvider serviceProvider,
        string name,
        bool allowDefaultForHostTenant = false)
    {
        var tenantAccessor = serviceProvider.GetRequiredService<ITenantAccessor>();
        var tenant = tenantAccessor.Tenant;

        if (tenant is null)
        {
            if (allowDefaultForHostTenant)
            {
                var config = serviceProvider.GetRequiredService<IConfiguration>();
                return config.GetConnectionString(name)
                    ?? throw new InvalidOperationException($"Missing host connection string '{name}'.");
            }
            throw new InvalidOperationException("No active tenant context; refusing to fall back to default database.");
        }

        return tenant.GetConnectionString(name)
            ?? throw new InvalidOperationException($"Tenant '{tenant.Id}' has no '{name}' connection string configured.");
    }
}
```

## 3. Bad-to-Good Hardening Diff: Secret Length Leak & Silent Fallback

```csharp
// [-] BAD (upstream sample shortcuts):
// 1. Leaks exact token length:
var masked = new string('*', contextValue.Length);
// 2. Falls back silently to default DB on missing tenant:
var conn = tenant?.GetConnectionString(name) ?? defaultConnectionString;

// [+] GOOD:
// 1. Fixed-length redaction marker hides both value and length:
var safeMasked = "***REDACTED***";
// 2. Fail-closed per-tenant connection lookup:
var safeConn = tenant?.GetConnectionString(name)
    ?? throw new InvalidOperationException($"Missing connection string '{name}' for tenant.");
```

## Checklist

- `[+]` Register `ConstantMaskAuthHeaderFilter` (and extend for custom secret-bearing activities) whenever HTTP workflows run in Elsa.
- `[+]` Enforce fail-closed tenant resolution in multi-tenant APIs and background dispatchers.
- `[+]` Keep Elsa SignalR endpoints disabled or strictly authenticated with bearer/cookie auth and CORS allowlists.
