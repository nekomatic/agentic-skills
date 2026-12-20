# Aspire CLI & Multi-Worktree Isolated Verification (`aspire start --isolated`)

## Context

When developing across multiple git worktrees or parallel agents on one machine, standard `aspire start` can collide on dashboard/service ports. The Aspire CLI supports **`aspire start --isolated`** plus deterministic resource-wait commands (`aspire wait`, `aspire doctor`). Workflow distilled from `SSWConsulting/SSW.VerticalSliceArchitecture` (`.claude/rules/verification.md`, MIT).

## 1. End-to-End Local Verification Loop

Scale verification to the change scope: runtime wiring changes (`Program.cs`, DI, EF mappings, `ServiceDefaults`, `AppHost`) deserve the full boot + health + smoke check sequence.

```powershell
# 1. Verify Debug + Release builds (Release enables TreatWarningsAsErrors in many repos)
dotnet build
dotnet build -c Release

# 2. Check local Aspire / container runtime prerequisites
aspire doctor

# 3. Boot stack in isolated mode (safe across parallel git worktrees!)
aspire start --isolated

# 4. Block until specific resources report healthy (no blind Sleep!)
aspire wait postgres
aspire wait orders-api

# 5. Inspect live resources / stop cleanly when finished
aspire stop
```

## 2. Multi-Worktree Port & Data Hygiene

| Concern | Shared Default (`aspire start`) | Isolated (`aspire start --isolated`) |
| --- | --- | --- |
| Dashboard / Endpoint Ports | Default configured ports (collision risk) | Ephemeral isolated ports per instance |
| Parallel Agent / Worktree Safety | `[-]` Clashes with other worktrees | `[+]` Safe side-by-side execution |
| Backing State Check | Verify DB name/volume isn't shared | Prefer ephemeral/config-flagged volumes |

## 3. Targeted Smoke Check After Health Goes Green

A `Healthy` resource check confirms startup wiring and DB reachability, **not** that the endpoint returns the right JSON contract. After `aspire wait <api>` succeeds:
- Call the endpoint you changed on both a **success** path (`200`/`201`) and at least one **validation / not-found** path (`400`/`404`).
- Call one untouched **baseline** endpoint to verify the host is serving normal traffic cleanly.
- Remember: `/swagger` (`NSwag` / `FastEndpoints`) and `/openapi/v1.json` (`Microsoft.AspNetCore.OpenApi`) are separate pipelines -- smoke-test the route your app actually maps.

## 4. Bad-to-Good Hardening Diff: Blind `Start-Sleep` Boot Verification

```powershell
# [-] BAD: Fixed sleep either wastes time or probes before migrations finish
Start-Job { dotnet run --project src/AppHost }
Start-Sleep -Seconds 15
Invoke-RestMethod "https://localhost:7255/orders" # Fails on cold pull or worktree clash!

# [+] GOOD: Isolated Aspire CLI + deterministic readiness wait
aspire start --isolated
aspire wait orders-api
```

## Checklist

- `[+]` Run `aspire doctor` first whenever containers or dev certificates fail to trust (`dotnet dev-certs https --trust`).
- `[+]` Always use `aspire start --isolated` inside secondary git worktrees or parallel agent sessions.
- `[+]` Follow `aspire wait <resource>` with a real HTTP smoke check of both happy-path and error-path status codes.
- `[-]` Do not leave orphan background AppHost processes running after smoke verification finishes.
