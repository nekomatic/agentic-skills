# Aspire Containers: Postgres, Redis, RabbitMQ, Mailpit & Volumes

## Context

Aspire manages local infrastructure containers through typed hosting packages (`Aspire.Hosting.PostgreSQL`, `Aspire.Hosting.Redis`, `Aspire.Hosting.RabbitMQ`) and generic `AddContainer(...)` helpers (e.g., `axllent/mailpit` for safe local SMTP capture). Choose volume persistence carefully to balance local dev ergonomics against clean CI isolation.

## 1. Wiring Typed Backing Resources + Mailpit SMTP Capture

Never point local dev or integration tests at a real SMTP server. Run `axllent/mailpit` as an Aspire container and pass its dynamic SMTP endpoint to services via `WithEnvironment(...)`. Pattern distilled from `Aaronontheweb/dotnet-skills` (`aspire-mailpit-integration`, MIT).

```csharp
var builder = DistributedApplication.CreateBuilder(args);

var pgPassword = builder.AddParameter("pg-password", secret: true);
var postgres = builder.AddPostgres("postgres", password: pgPassword)
    .WithLifetime(ContainerLifetime.Persistent)
    .WithDataVolume("app-pg-data")
    .AddDatabase("appdb");

var redis = builder.AddRedis("redis")
    .WithLifetime(ContainerLifetime.Persistent);

var rabbit = builder.AddRabbitMQ("messaging")
    .WithManagementPlugin();

// Mailpit captures all outgoing email locally without sending real mail:
var mailpit = builder.AddContainer("mailpit", "axllent/mailpit")
    .WithHttpEndpoint(targetPort: 8025, name: "ui")
    .WithEndpoint(targetPort: 1025, name: "smtp");

builder.AddProject<Projects.MyApp_Api>("api")
    .WithReference(postgres)
    .WithReference(redis)
    .WithReference(rabbit)
    .WithEnvironment("Smtp__Host", mailpit.GetEndpoint("smtp").Property(EndpointProperty.Host))
    .WithEnvironment("Smtp__Port", mailpit.GetEndpoint("smtp").Property(EndpointProperty.Port))
    .WaitFor(postgres)
    .WaitFor(redis)
    .WaitFor(rabbit);

builder.Build().Run();
```

## 2. `WithDataVolume` vs Ephemeral Lifecycle Matrix

| Setting | Best Fit | Risk / Caveat |
| --- | --- | --- |
| `WithDataVolume("name")` + `ContainerLifetime.Persistent` | Local inner-loop dev | Stale schema/seed data can mask migration bugs; wipe periodically |
| Ephemeral (default, no volume) | CI / `Aspire.Hosting.Testing` / isolated worktrees | Slower cold start; guarantees clean DB per run |
| `WithBindMount(hostPath, containerPath)` | Static seed SQL scripts (read-only: `isReadOnly: true`) | Host OS path differences between Windows and Linux |

## 3. Bad-to-Good Hardening Diff: Fixed Host Ports & Writable Mounts

```csharp
// [-] BAD: Fixed host ports collide across worktrees/CI; real SMTP credentials in dev config
var badMail = builder.AddContainer("mailpit", "axllent/mailpit")
    .WithHttpEndpoint(port: 8025, targetPort: 8025, name: "ui")
    .WithEndpoint(port: 1025, targetPort: 1025, name: "smtp");

// [+] GOOD: Dynamic host port allocation (targetPort only) + read-only seed mount if needed
var goodMail = builder.AddContainer("mailpit", "axllent/mailpit")
    .WithHttpEndpoint(targetPort: 8025, name: "ui")
    .WithEndpoint(targetPort: 1025, name: "smtp");
```

## Checklist

- `[+]` Pin container image tags (e.g., `axllent/mailpit:v1.22`) in team repos for reproducible builds instead of mutable `:latest`.
- `[+]` Omit explicit host `port:` unless an external tool genuinely demands a fixed port -- let Aspire allocate ephemeral ports to avoid worktree conflicts.
- `[+]` Mark seed-script bind mounts `isReadOnly: true`.
- `[-]` Never leave `WithDataVolume` enabled unconditionally in automated integration tests.
