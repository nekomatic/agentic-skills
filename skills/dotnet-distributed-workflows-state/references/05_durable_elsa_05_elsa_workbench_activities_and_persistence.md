# Elsa Workflows: Workbench Setup, Custom Activities & Persistence

## Context

`elsa-workflows/elsa-core` (`main @ 76496bf`, MIT) provides modular code-first and designer-backed workflow execution. Upstream workbench inspected: `extensions/samples/workbench/Elsa.Server.Web/Program.cs`, `Activities/CheckedActivity.cs`, and `Enums/PersistenceProvider.cs`. Always enable `ObjectConverter.StrictMode = true` (as done in `Program.cs` L98) to avoid silent lossy type coercion.

## 1. Modular `AddElsa(...)` Host Setup

Pick one explicit persistence provider (EF Core PostgreSQL/SQL Server or MongoDB) for production -- never leave in-memory stores enabled outside local smoke tests.

```csharp
using Elsa.Expressions.Helpers;
using Elsa.Extensions;
using Elsa.Persistence.EFCore.Extensions;
using Elsa.Persistence.EFCore.Modules.Management;
using Elsa.Persistence.EFCore.Modules.Runtime;
using Microsoft.AspNetCore.Builder;

internal static class ElsaSetup
{
    public static void Configure(WebApplicationBuilder builder, string postgresConnectionString)
    {
        // Reject silent/unsafe implicit conversions during workflow expression evaluation:
        ObjectConverter.StrictMode = true;

        builder.Services.AddElsa(elsa =>
        {
            elsa.UseWorkflowManagement(m => m.UseEntityFrameworkCore(ef => ef.UsePostgreSql(postgresConnectionString)));
            elsa.UseWorkflowRuntime(r => r.UseEntityFrameworkCore(ef => ef.UsePostgreSql(postgresConnectionString)));

            elsa.UseIdentity(id => id.UseAdminUserProvider());
            elsa.UseDefaultAuthentication();
            elsa.UseWorkflowsApi();
            elsa.UseScheduling();
            elsa.AddWorkflow<InvoiceApprovalWorkflow>();
        });
    }
}
```

## 2. Code-First `WorkflowBase` with Typed Inputs & Bookmarks

Model durable waits using built-in blocking activities (bookmarks) rather than polling loops. Keep workflow state small and serializable.

```csharp
using Elsa.Workflows;
using Elsa.Workflows.Activities;
using Elsa.Workflows.Memory;
using Elsa.Workflows.Models;

internal sealed class InvoiceApprovalWorkflow : WorkflowBase
{
    protected override void Build(IWorkflowBuilder builder)
    {
        var invoiceId = builder.WithVariable<string>();

        builder.Root = new Sequence
        {
            Activities =
            {
                new SetVariable<string>(invoiceId, context => context.GetInput<string>("InvoiceId") ?? string.Empty),
                new ValidateInvoiceActivity { InvoiceId = new Input<string>(invoiceId) },
                new WriteLine(context => $"Invoice {invoiceId.Get(context)} validated.")
            }
        };
    }
}

internal sealed class ValidateInvoiceActivity : CodeActivity<bool>
{
    public Input<string> InvoiceId { get; set; } = new(string.Empty);

    protected override void Execute(ActivityExecutionContext context)
    {
        var id = InvoiceId.Get(context);
        if (string.IsNullOrWhiteSpace(id))
        {
            context.AddExecutionLogEntry("Error", "InvoiceId cannot be empty.");
            context.SetResult(false);
            return;
        }
        context.SetResult(true);
    }
}
```

## 3. Persistence Provider Selection (`PersistenceProvider` Enum)

| Provider | Production Suitability | Notes |
| --- | --- | --- |
| `EntityFrameworkCore` (PostgreSQL / SQL Server) | `[+]` | Transactional, familiar ops, supports distributed locking |
| `MongoDb` | `[+]` | Good fit for document-heavy workflow definitions |
| `Dapper` (read-heavy) | `[ ]` | Pair with schema migrations; inspect query parameterization |
| In-Memory | `[-]` | Ephemeral; loses all running workflows and bookmarks on restart |

## Checklist

- `[+]` Set `ObjectConverter.StrictMode = true;` before `builder.Build`.
- `[+]` Pair distributed `WorkflowRuntime` deployments with a real distributed lock provider (PostgreSQL/Redis) via `Medallion.Threading.*` rather than local file-system locks.
- `[-]` Do not enable SignalR hubs (`useSignalR = false` note in `Elsa.Server.Web/Program.cs` L91) until your UI sends authenticated requests.
