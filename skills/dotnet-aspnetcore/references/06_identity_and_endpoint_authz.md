# 06. Identity Endpoints & Endpoint Authorization (.NET 8--10)

Integrate endpoint-level authorization, declarative requirements, ASP.NET Core
Identity APIs, `.NET 10` WebAuthn passkeys, and safe web sign-in/sign-out flows.
(Deep IdP/OAuth architecture, DPoP cryptography, mTLS, and secret rotation are
separate security-domain concerns.)

## 1. Fail-Closed `FallbackPolicy` & `RequireAuthorization`

Always set a fail-closed `FallbackPolicy` so unannotated endpoints require
authentication by default, and attach named policies on every `MapGroup`:

```csharp
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build())
    .AddPolicy("OrdersWrite", policy => policy
        .RequireAuthenticatedUser()
        .RequireClaim("scope", "orders.write"));
```

## 2. Declarative Attributes with `IAuthorizationRequirementData` (`.NET 8+`)

Replace string-concatenated custom `IAuthorizationPolicyProvider` boilerplate
with strongly typed attributes implementing `IAuthorizationRequirementData`.
Inject `TimeProvider` for deterministic testing:

```csharp
using Microsoft.AspNetCore.Authorization;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
internal sealed class MinimumAgeAuthorizeAttribute(int age)
    : AuthorizeAttribute, IAuthorizationRequirementData
{
    public int Age { get; } = age;

    public IEnumerable<IAuthorizationRequirement> GetRequirements()
    {
        yield return new MinimumAgeRequirement(Age);
    }
}

internal sealed record MinimumAgeRequirement(int MinimumAge) : IAuthorizationRequirement;

internal sealed class MinimumAgeAuthorizationHandler(TimeProvider time)
    : AuthorizationHandler<MinimumAgeRequirement>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        MinimumAgeRequirement requirement)
    {
        var dobValue = context.User.FindFirst("birthdate")?.Value;
        if (DateOnly.TryParse(dobValue, CultureInfo.InvariantCulture, out var dob))
        {
            var today = DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
            var age = today.Year - dob.Year;
            if (dob > today.AddYears(-age)) age--;
            if (age >= requirement.MinimumAge)
            {
                context.Succeed(requirement);
            }
        }
        // Do NOT call context.Fail() when alternative handlers may succeed
        return Task.CompletedTask;
    }
}
```

Register `AddSingleton<IAuthorizationHandler, MinimumAgeAuthorizationHandler>()`
(use `Scoped` if the handler injects a `DbContext`). Apply on Minimal APIs or
controllers (`[MinimumAgeAuthorize(21)]`).

## 3. `AddIdentityCore<T>` & `MapIdentityApi<T>` (`.NET 8+`)

For API backends without MVC Razor Identity UI, prefer `AddIdentityCore<T>`
over `AddIdentity<T>`, enforce hardened password/lockout defaults, and wrap
`MapIdentityApi<T>` in a strictly rate-limited route group:

```csharp
builder.Services.AddIdentityCore<AppUser>(options =>
{
    options.Password.RequiredLength = 12;
    options.Password.RequireDigit = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireNonAlphanumeric = true;
    options.User.RequireUniqueEmail = true;
    options.SignIn.RequireConfirmedAccount = true;
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
})
.AddRoles<IdentityRole>()
.AddEntityFrameworkStores<AppDbContext>()
.AddDefaultTokenProviders()
.AddApiEndpoints();

app.MapGroup("/auth")
    .RequireRateLimiting("AuthStrict")
    .MapIdentityApi<AppUser>();
```

Guard `UserManager.GetUserAsync(User)` null results cleanly (`if (user is null)
return TypedResults.Unauthorized();`) instead of using `user!` null-forgiving
operators. Use built-in token providers for email confirmation, password reset,
and TOTP 2FA (`AuthenticatorTokenProvider`), and audit `SecurityStampChanged`.

## 4. `.NET 10` WebAuthn Passkeys

Enable `IdentitySchemaVersions.Version3` (run EF Core migrations afterward) and
pin `IdentityPasskeyOptions.ServerDomain` strictly to your HTTPS relying-party
domain -- never copy an unvalidated `Host` header:

```csharp
builder.Services.AddIdentity<AppUser, IdentityRole>(options =>
{
    options.Stores.SchemaVersion = IdentitySchemaVersions.Version3;
    options.SignIn.RequireConfirmedAccount = true;
})
.AddEntityFrameworkStores<AppDbContext>()
.AddDefaultTokenProviders();

builder.Services.Configure<IdentityPasskeyOptions>(options =>
{
    options.ServerDomain = builder.Configuration["Passkeys:RpId"];
    options.AuthenticatorTimeout = TimeSpan.FromMinutes(3);
    options.ChallengeSize = 32;
});
```

Apply `RequireRateLimiting("AuthStrict")` to passkey challenge and sign-in
endpoints (`MakePasskeyRequestOptionsAsync` / `PasskeySignInAsync`).

## 5. Cookie + OIDC Web Sign-In Boundaries

- Name session cookies `__Host-AppAuth` with `HttpOnly = true`,
  `SecurePolicy = CookieSecurePolicy.Always`, `SameSite = SameSiteMode.Lax`
  (required for top-level OIDC redirects), and `ITicketStore` for large tokens.
- Return `401` / `403` (not `302` HTML login redirects) on `/api` paths via
  `OnRedirectToLogin` and `OnRedirectToAccessDenied`.
- Always implement sign-out as `POST` (protected by antiforgery), never `GET`.
- Validate `returnUrl` using `RedirectHttpResult.IsLocalUrl` (`.NET 10`).

## Checklist

- `[ ]` Fail-closed `FallbackPolicy` configured; every `.AllowAnonymous()` is explicitly justified.
- `[ ]` `IAuthorizationRequirementData` handlers use `TimeProvider` and avoid calling `context.Fail()` unless denying all paths.
- `[ ]` `MapIdentityApi` and passkey endpoints run inside strictly rate-limited route groups.
- `[ ]` `IdentityPasskeyOptions.ServerDomain` is pinned to the verified HTTPS RP domain.
- `[ ]` `/api` calls return `401`/`403` instead of redirecting to login pages; logout uses `POST`.
