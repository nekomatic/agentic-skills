# Aspire Antipatterns: Hardcoded Ports, Secrets & Prod Boundary Diffs

## Context

This reference catalogs the most common security and reliability mistakes when adopting `.NET Aspire` (`net8.0`--`net10.0`), paired with concise bad-to-good hardening diffs.

## 1. Diff: Hardcoded `localhost` Ports vs Service Discovery

```csharp
// [-] BAD: Hardcoded port breaks in Docker, CI, Aspire replicas, and parallel worktrees
builder.Services.AddHttpClient("billing", c =>
    c.BaseAddress = new Uri("https://localhost:7142"));

// [+] GOOD: Service discovery name matching AppHost AddProject(..., "billing-api")
builder.Services.AddHttpClient("billing", c =>
    c.BaseAddress = new Uri("https://billing-api")); // Use https+http:// only for local dev if needed
```

## 2. Diff: Plaintext Credentials in `AppHost` vs `AddParameter(secret: true)`

```csharp
// [-] BAD: Plaintext secret committed to git inside AppHost/Program.cs
var badDb = builder.AddPostgres("postgres")
    .WithEnvironment("POSTGRES_PASSWORD", "DevSecret123!");
var badApi = builder.AddProject<Projects.Orders_Api>("api")
    .WithEnvironment("Stripe__ApiKey", "sk_live_example_never_commit");

// [+] GOOD: Marked secret parameters resolved from user-secrets, env vars, or Key Vault
var pgPassword = builder.AddParameter("postgres-password", secret: true);
var stripeKey = builder.AddParameter("stripe-api-key", secret: true);

var goodDb = builder.AddPostgres("postgres", password: pgPassword);
var goodApi = builder.AddProject<Projects.Orders_Api>("api")
    .WithReference(goodDb)
    .WithEnvironment("Stripe__ApiKey", stripeKey)
    .WaitFor(goodDb);
```

## 3. Diff: Public Unauthenticated `/health` Details & Dashboard Exposure

- **Never** expose the Aspire developer dashboard publicly or without authentication outside localhost/dev environments.
- **Never** deploy `AppHost` itself as a production process manager -- publish individual services (containers / Azure Container Apps / Kubernetes) with managed DBs, TLS termination, least-privilege IAM, and network-isolated `/health` endpoints.

```csharp
// [-] BAD: Exposes full dependency connection status & exception details on public internet
app.MapHealthChecks("/health");

// [+] GOOD: Require internal host/auth policy or minimal status output in Production
if (app.Environment.IsDevelopment())
{
    app.MapDefaultEndpoints();
}
else
{
    app.MapHealthChecks("/alive", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
    {
        Predicate = r => r.Tags.Contains("live")
    });
    app.MapHealthChecks("/health").RequireHost("*:8081"); // Internal management port only
}
```

## Quick Triage Table

| Symptom | Root Cause | Fix |
| --- | --- | --- |
| Cold boot fails with DB connection refused | Missing `.WaitFor(postgres)` / `.WaitForCompletion(migrations)` | Chain explicit `WaitFor` dependencies |
| Parallel worktree boot fails: port in use | Fixed `port:` or plain `aspire start` | Omit host `port:` and run `aspire start --isolated` |
| Linux CI crashes: `inotify` limit exceeded | Too many config reload watchers in test hosts | Set `DOTNET_HOSTBUILDER__RELOADCONFIGONCHANGE=false` |
| Secret appears in dashboard logs / git diff | `WithEnvironment("KEY", "literal")` | Use `builder.AddParameter("name", secret: true)` |
| Traffic retries amplify 3x9=27 times | Double `Polly` retry atop `AddStandardResilienceHandler` | Keep one retry layer with explicit budget |
| Production downgrade to plaintext HTTP | `"https+http://..."` used outside Dev | Pin `"https://..."` in Production |
