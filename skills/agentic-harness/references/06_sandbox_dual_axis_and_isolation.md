# Dual-Axis Sandboxing, Folder Trust & Worktree Isolation

Model agent permissions as two **orthogonal** axes: what the OS technically
allows (`sandbox_mode`) versus when a human is prompted (`approval_policy`).

## Orthogonal Security Matrix

| `sandbox_mode` (Capability) | `approval_policy: on-request` | `approval_policy: granular` | `approval_policy: never` |
| --- | --- | --- | --- |
| `read-only` | Read-only; asks before escalation | Fine-grained per-category booleans | Headless audit; auto-rejects writes |
| `workspace-write` (default) | Edits workspace; asks before outside FS/net | Explicit allowlist per category | CI worker; **rejects** out-of-scope ops |
| `danger-full-access` (disposable VM only) | Unsandboxed host | High risk | Unattended full host (`[-]` banned outside VMs) |

**Critical invariant**: `approval_policy = "never"` suppresses prompts by
**rejecting** out-of-scope operations -- never by elevating privileges.

## Default-Closed Workspace Sandbox Configuration

```toml
# Default-closed dual-axis sandbox profile
sandbox_mode = "workspace-write"
approval_policy = "on-request"

[sandbox_workspace_write]
network_access = false
writable_roots = []
```

- Use `read-only` for research, review, and verifier agents.
- Avoid broad `writable_roots` entries (`/`, `C:\`, `~`, `$HOME`, `..`).
- Reserve `danger-full-access` strictly for ephemeral disposable VMs or `--rm`
  containers with zero host credentials mounted and an external egress allowlist.
- Pair local sandbox defaults with server-side CI branch protection, IAM, and
  secret managers; local config files do not stop a local administrator.

## OS Sandbox Backends

| Backend | Platform | Isolation Mechanism | Operational Note |
| --- | --- | --- | --- |
| Windows Native (`icacls`) | Windows | Low Mandatory Integrity | Persistent ACL changes; reset manually if needed |
| macOS Seatbelt (`sandbox-exec`) | macOS | Profile-based FS + network | Prefer restrictive proxied profiles |
| Linux Bubblewrap (`bwrap`) | Linux | Namespaces + bind mounts | Lightweight default CLI isolation |
| Docker / Podman / gVisor (`runsc`) | Cross-platform | Container / user-space kernel | On Windows, prefer `wsl docker run --rm` with minimal mounts |
| Cloud Agents | Cloud | Ephemeral VM + egress firewall | Pair with short-lived scoped tokens |

## Folder Trust Gate Sequence

Always resolve **workspace folder trust** *before* loading any project-local
hooks, MCP servers, `.toml` commands, `sandbox.bashrc`, or Seatbelt profiles:

```text
Open Repository Directory
        |
        v
Is folder in trustedFolders allowlist?
  |                   |
 NO                  YES
  |                   |
  v                   v
Safe Mode:        Load project hooks,
- No project hooks  MCP configs, custom
- No project MCP    sandbox profiles &
- Read-only / ask   skills (still gated
  before actions    by command-identity trust)
```

Some CLIs leave folder trust **disabled by default**. Explicitly enable folder
trust before opening cloned or third-party repositories. Never set
`trusted_folders: false`, `auto_trust: true`, or `skip_trust: true`.

## `git worktree` Isolation for Parallel Sessions

When multiple coding sessions edit the same repository concurrently:

1. Check existing worktrees first (`git worktree list`).
2. Create an isolated worktree per concurrent writer so diffs never collide.
3. Never remove a worktree or kill an isolated worker before landing or
   exporting its commits/patches.

## Checklist

- [+] `sandbox_mode = "workspace-write"`, `network_access = false`, `writable_roots = []`.
- [+] Zero `danger-full-access` outside disposable VMs/containers.
- [+] Folder trust explicitly enabled before opening untrusted clones.
- [+] Concurrent writers isolated in separate `git worktree` checkouts.
