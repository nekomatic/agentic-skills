# 02. Authorization Requirements, Ownership & Lockout (.NET 8--10)

## Decision Table: Authorization Mechanism

| Requirement Type | Preferred Mechanism | Avoid |
| --- | --- | --- |
| Endpoint group default | `.RequireAuthorization("Policy")` + global `FallbackPolicy` | Per-route opt-in auth |
| Parameterized policy (`[MinimumAge(21)]`) | `IAuthorizationRequirementData` attribute | String-encoded custom `IAuthorizationPolicyProvider` |
| Resource ownership / CRUD (IDOR defense) | `AuthorizationHandler<OperationAuthorizationRequirement, TResource>` | Role-only check without owner/tenant match |
| User identity comparison | Immutable `sub` / `oid` claim (`Ordinal`) | Mutable `User.Identity.Name` or email |
| High-security account status | DB-backed active / lockout / security-stamp check | Trusting stale long-lived cookie claims alone |
| External policy engine HTTP call | Short-TTL cached client + `Uri.EscapeDataString` | Uncached string-concatenated URL calls |

## 1. Fail-Closed `FallbackPolicy`

Always configure a restrictive global `FallbackPolicy` so new undecorated
endpoints cannot accidentally ship anonymously reachable. Mark intentionally
public endpoints (such as `/healthz` or login callbacks) explicitly with
`.AllowAnonymous()`.

```csharp
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build())
    .AddPolicy("OrdersWrite", policy => policy
        .RequireAuthenticatedUser()
        .RequireClaim("scp", "orders.write"));
```

## 2. Declarative `IAuthorizationRequirementData`

Replace brittle magic-string policy names with strongly typed attributes
implementing both `AuthorizeAttribute` and `IAuthorizationRequirementData`.
Inject `TimeProvider` so time-dependent checks stay deterministic in tests.

```csharp
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
internal sealed class MinimumAgeAttribute(int age)
    : AuthorizeAttribute, IAuthorizationRequirementData
{
    public int Age { get; } = age;

    public IEnumerable<IAuthorizationRequirement> GetRequirements() =>
        [new MinimumAgeRequirement(Age)];
}

internal sealed record MinimumAgeRequirement(int MinimumAge) : IAuthorizationRequirement;

internal sealed class MinimumAgeHandler(TimeProvider timeProvider)
    : AuthorizationHandler<MinimumAgeRequirement>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        MinimumAgeRequirement requirement)
    {
        var dobRaw = context.User.FindFirst("birthdate")?.Value;
        if (DateOnly.TryParseExact(
                dobRaw,
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var dob))
        {
            var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
            var age = today.Year - dob.Year - (today < dob.AddYears(today.Year - dob.Year) ? 1 : 0);
            if (age >= requirement.MinimumAge)
            {
                context.Succeed(requirement);
            }
        }

        return Task.CompletedTask;
    }
}
```

## 3. Resource-Based Ownership & Tenant Isolation (IDOR Defense)

Fail closed: call `context.Succeed(requirement)` only when immutable `sub`/`oid`
(and `tid` / `tenant_id` in multi-tenant B2B systems) match the resource.

```csharp
internal sealed record DocumentRecord
{
    public required string Id { get; init; }
    public required string TenantId { get; init; }
    public required string OwnerSubjectId { get; init; }
}

internal sealed class DocumentOwnerHandler
    : AuthorizationHandler<OperationAuthorizationRequirement, DocumentRecord>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        OperationAuthorizationRequirement requirement,
        DocumentRecord resource)
    {
        var subject = context.User.FindFirst("sub")?.Value;
        var tenant = context.User.FindFirst("tid")?.Value;

        if (subject is not null &&
            tenant is not null &&
            string.Equals(subject, resource.OwnerSubjectId, StringComparison.Ordinal) &&
            string.Equals(tenant, resource.TenantId, StringComparison.Ordinal))
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
```

Return `404 NotFound` instead of `403 Forbid` on non-owned IDs when preventing
resource-existence enumeration matters. For list endpoints (`GET /api/orders`),
filter by owner and tenant inside the database query rather than loading all
rows and filtering in memory.

## 4. Lockout & Security-Stamp Enforcement

```diff
- if (doc.OwnerName == context.User.Identity?.Name) // Mutable display name!
-     context.Succeed(requirement);
- if (user is null) return AuthenticateResult.Fail("Missing user"); // Skips lockout!
+ var subject = context.User.FindFirst("sub")?.Value;
+ if (subject is not null && string.Equals(subject, doc.OwnerSubjectId, StringComparison.Ordinal))
+     context.Succeed(requirement);
+ if (user is null || user.IsLockedOut) return AuthenticateResult.Fail("User unavailable");
```

Never skip `IsLockedOut` or security-stamp checks in custom DB-backed
authentication handlers. When forwarding route or query identifiers to an
external policy engine (OPA, Cedar, or internal HTTP PDP), escape inputs with
`Uri.EscapeDataString` to prevent path traversal or query injection.

## 5. Verification Checklist

- `[ ]` Global `FallbackPolicy` fails closed; `.AllowAnonymous()` is explicit and audited.
- `[ ]` Handlers compare immutable `sub`/`oid` (and `tid` if multi-tenant), never display names or emails.
- `[ ]` Bare `[Authorize]` is replaced with scope/role/resource policies on privileged or mutating routes.
- `[ ]` Database-backed handlers check lockout, revocation, and security-stamp state.
- `[ ]` Date/age checks use `DateOnly.TryParseExact` and injected `TimeProvider`.
- `[ ]` Integration tests verify `200` (owner) and `403`/`404` (other user, wrong tenant, locked-out user).
