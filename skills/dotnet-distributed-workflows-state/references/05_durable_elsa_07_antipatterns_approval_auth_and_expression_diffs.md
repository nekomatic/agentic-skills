# Durable Task & Elsa Antipatterns: Auth, Queries & Expressions

## Context

This catalog summarizes the highest-severity security, performance, and reliability traps across `microsoft/durabletask-dotnet` and `elsa-workflows/elsa-core`, paired with concise `.NET 8/9/10` diffs.

## 1. Diff: `AllowAnonymous` Workflow Starters & Approval Webhooks

Never expose HTTP endpoints that start orchestrations, raise approval events, or resume Elsa bookmarks anonymously. Verify caller identity **and** tenant/instance ownership before mutating workflow state.

```csharp
// [-] BAD: Anyone on the network can approve any workflow instance!
app.MapPost("/approvals/{instanceId}", async (string instanceId, ApprovalDecision body, DurableTaskClient client) =>
    await client.RaiseEventAsync(instanceId, "ApprovalEvent", body))
    .AllowAnonymous();

// [+] GOOD: Authenticate, authorize policy, and stamp server-derived actor identity!
app.MapPost("/approvals/{instanceId}", async (
    string instanceId,
    bool approved,
    System.Security.Claims.ClaimsPrincipal user,
    DurableTaskClient client,
    CancellationToken ct) =>
{
    var actorId = user.FindFirst("sub")?.Value;
    if (string.IsNullOrEmpty(actorId))
        return Results.Unauthorized();

    await client.RaiseEventAsync(
        instanceId,
        "ApprovalEvent",
        new ApprovalDecision(approved, actorId),
        ct);
    return Results.Accepted();
}).RequireAuthorization("Approvals.Decide");
```

## 2. Diff: Untrusted Dynamic Expressions in Elsa (RCE / Injection Risk)

Elsa supports JavaScript, Liquid, and C# dynamic expressions for designer workflows. Allowing untrusted end-users to author arbitrary workflow expressions creates **remote code execution / sandbox escape** risk.

```csharp
// [-] BAD: Accepting arbitrary user-submitted JS/C# expression strings into workflow definitions
var userExpr = request.Formula; // Unvalidated untrusted input!
// Executing userExpr in an unrestricted scripting engine risks RCE / SSRF / secret exfil.

// [+] GOOD: Allowlist approved workflow templates & typed parameters (no raw code eval)
var allowedTemplates = new HashSet<string>(StringComparer.Ordinal) { "invoice-approval-v1", "refund-review-v2" };
if (!allowedTemplates.Contains(request.TemplateId))
    return Results.BadRequest("Unsupported workflow template.");

// Restrict dynamic designer access strictly to authenticated internal admins.
```

## 3. Diff: Unindexed `Query.Contains(...)` Scans & Plaintext History

```csharp
// [-] BAD: Full-table LIKE '%needle%' scan + raw PII logged in orchestration input
var badMatches = await db.WorkflowInstances
    .Where(w => w.DefinitionId.Contains(search))
    .ToListAsync(ct);

// [+] GOOD: Exact/prefix indexed lookup + paginated bounds + opaque entity IDs only
var goodMatches = await db.WorkflowInstances
    .AsNoTracking()
    .Where(w => w.DefinitionId == exactDefinitionId)
    .OrderByDescending(w => w.CreatedAt)
    .Take(Math.Clamp(pageSize, 1, 100))
    .ToListAsync(ct);
```

## Quick Triage Table

| Symptom / Finding | Root Cause | Fix |
| --- | --- | --- |
| Anyone can trigger approvals/workflows | `.AllowAnonymous` HTTP route | `.RequireAuthorization(...)` + server-derived actor ID |
| Secret length visible in Elsa logs | `new string('*', value.Length)` | Constant `"***REDACTED***"` filter |
| Tenant sees another tenant's workflows | Missing tenant conn fallback to default | Fail closed when tenant conn is null |
| RCE exposure in multi-tenant workflow builder | Untrusted dynamic JS/C# expressions | Template allowlist + admin-only designer |
| Orchestrator replays crash after deploy | In-place mutation of existing version | `[DurableTask(Version = "...")]` or `UseVersioning` |
| Duplicate log entries during replay | Raw `ILogger` inside orchestrator | `CreateReplaySafeLogger` / `ReplaySafeLoggerFactory` |
