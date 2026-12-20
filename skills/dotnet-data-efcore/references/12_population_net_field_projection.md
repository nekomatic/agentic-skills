# 12. Selective Field Projection & Population .NET (.NET 8--10)

Selective REST field projection (`?fields=id,name,address.city`) lets diverse
clients request only the subset of fields they need without proliferating
single-use DTOs or adopting full GraphQL infrastructure.

## Trade-Offs vs. Other Shaping Approaches

| Approach | Flexibility | Complexity | Cacheability | Native AOT |
| --- | --- | --- | --- | --- |
| Fixed DTOs / View Models | Low | Low | High (stable URL) | `[+]` First-class |
| Selective `?fields=` projection | Medium | Low-Medium | Medium (include `fields` in cache key) | Caution (reflection) |
| GraphQL (Hot Chocolate) | High | High | Low (persisted queries) | Caution |
| OData `$select` | High | Medium | Medium | Caution |

Prefer dedicated immutable DTOs for stable, well-known contracts. Reserve
`?fields=` projection for APIs with highly varied consumers where bandwidth
over-fetching is measured.

## Hardened Allowlist & Bounds (Critical Security Rules)

Never project arbitrary property names directly from reflection:

1. **Strict allowlist**: explicitly enumerate projectable fields per DTO type
   so sensitive properties (`PasswordHash`, `InternalNotes`, `TenantSecret`) can
   never be exposed regardless of query string input.
2. **Reject unknown fields with HTTP `400`** instead of silently ignoring typos.
3. **Bound count and nesting depth** (e.g., max `20` fields, max `3` dot levels)
   to prevent reflection/CPU amplification.
4. **Cache metadata** in a `FrozenDictionary` / `ConcurrentDictionary` per type
   to avoid repeated `GetProperty` lookups.
5. **Pair with EF Core `.Select(...)`** so excluded columns are not even read
   from the database when queries are fixed-shape.
6. **Include `fields` in response cache keys** (`VaryByQuery("fields")`) so
   projected payloads never poison full-response caches.

## Minimal Hardened Field Projector (JIT Hosts Only)

Reflection-based `PropertyInfo.GetValue` is **not** Native AOT-safe; on AOT
hosts use a compile-time `switch` projection over known allowlisted DTO fields.

```csharp
using System.Collections.Frozen;
using System.Reflection;

internal sealed class AllowlistedFieldProjector<T> where T : class
{
    private readonly FrozenDictionary<string, PropertyInfo> _allowed;
    private readonly int _maxFields;

    public AllowlistedFieldProjector(IEnumerable<string> allowedFieldNames, int maxFields = 20)
    {
        _maxFields = maxFields;
        var map = new Dictionary<string, PropertyInfo>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in allowedFieldNames)
        {
            var prop = typeof(T).GetProperty(
                name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
            if (prop is not null && prop.CanRead)
                map[name] = prop;
        }
        _allowed = map.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
    }

    public bool TryProject(
        T source,
        string? rawFields,
        out Dictionary<string, object?> projected,
        out string? error)
    {
        projected = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        error = null;

        if (string.IsNullOrWhiteSpace(rawFields))
        {
            foreach (var (name, prop) in _allowed)
                projected[name] = prop.GetValue(source);
            return true;
        }

        var parts = rawFields.Split(
            ',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (parts.Length > _maxFields)
        {
            error = $"Too many fields requested. Maximum is {_maxFields}.";
            return false;
        }

        foreach (var field in parts)
        {
            if (field.Contains('.', StringComparison.Ordinal) && field.Count(c => c == '.') > 2)
            {
                error = $"Field '{field}' exceeds maximum nesting depth of 3.";
                return false;
            }
            if (!_allowed.TryGetValue(field, out var prop))
            {
                error = $"Field '{field}' is not allowed or does not exist.";
                return false;
            }
            projected[prop.Name] = prop.GetValue(source);
        }

        return true;
    }
}
```

## Nested Dot-Notation Guidance

When supporting nested paths (`address.city`), validate the **full dot path**
against a precomputed allowlist (`"id"`, `"name"`, `"address.city"`,
`"address.country"`) rather than walking arbitrary object graphs dynamically,
and cap depth at `<= 3` segments. Never emit `!` null-forgiving casts when
initializing nested dictionaries:

```csharp
if (!target.TryGetValue(segment, out var existing)
    || existing is not Dictionary<string, object?> nested)
{
    nested = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
    target[segment] = nested;
}
```

## Checklist

- [ ] Projectable fields come from an explicit allowlist (zero sensitive/internal properties).
- [ ] Unknown fields return HTTP `400 Bad Request` with a clear error message.
- [ ] Field count (e.g., `<= 20`) and nesting depth (e.g., `<= 3`) are capped before reflection.
- [ ] `PropertyInfo` lookups are cached once via `FrozenDictionary` / `ConcurrentDictionary`.
- [ ] Output cache keys vary by the normalized `fields` query parameter.
- [ ] Native AOT endpoints use fixed DTOs or compile-time `switch` maps instead of reflection.
