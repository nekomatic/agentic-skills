# Docker, Compose, BuildKit, Podman & WSL2 / Local Runtimes

| Field | Value |
| --- | --- |
| **Domain** | `containers-wsl-k8s-and-lxc` (Domain 29, `INV-036` Doc 1/2) |
| **Target Scope** | Local & CI container runtimes (Docker Desktop vs Native Docker Engine in WSL2 vs Rootless Podman vs Lima/Rancher Desktop), BuildKit, Compose, and WSL2 configuration |
| **Side** | Dev Workstation / CI Runner / Single-Node Linux Host |
| **Stage 4 Skills** | Deferred (knowledge & examples only per multi-subject policy) |
| **Justification Rubric** | [methodology.md](../../methodology.md) (5-Pillar Rubric) |
| **Primary Evidence** | `INV-036/01` (`P01`--`P14`) |
| **Cross-Linked Docs** | [local-onprem-testing-and-emulators.md](../../cloud-iac/providers-iac-emulators/local-onprem-testing-and-emulators.md) (`INV-023/03`), [vms-containers-k8s-serverless-and-sdlc-gitops.md](../../architecture/solution-and-backend/vms-containers-k8s-serverless-and-sdlc-gitops.md) (`INV-024/02`) |

---

## 1. Context & When to Apply

Use this guide when standardizing local container runtimes on Windows (WSL2), macOS, or Linux, authoring reproducible/secret-safe BuildKit Dockerfiles, orchestrating multi-service Compose stacks, or migrating single-node services to rootless Podman Quadlets.

**Scope & hygiene**: Stage 4 skills are **deferred**. All snippets below are minimal, original illustrations.

---

## 2. Decision & Justification Matrix (`[+]` vs. `[ ]` vs. `[-]`)

| ID | Status | Pattern / Decision | Primary Evidence | 5-Pillar Summary (Correctness / Sec / Perf / Maint / Ops) |
| --- | --- | --- | --- | --- |
| `BP-01` | `[+]` | Reproducible BuildKit builds (`--source-policy-file`, `SOURCE_DATE_EPOCH`) | `P01`, `P02` (`moby/buildkit`) | Pins mutable tags to digests; enables deterministic OCI digests & SLSA |
| `BP-02` | `[+]` | `RUN --mount=type=secret` & `RUN --mount=type=cache` + multi-stage distroless | `P03`, `P04`, `P14` | Zero credentials in layers; fast CI rebuilds; tiny minimal attack surface |
| `BP-03` | `[+]` | Compose `depends_on: condition: service_healthy`, `init: true` & `secrets` | `P05` (`docker/compose`) | Kills boot-order race conditions and forwards signals cleanly |
| `BP-04` | `[+]` | Compose inner-loop `docker compose watch --prune` | `P06` (`compose_watch.md`) | Fast local sync/rebuild while auto-pruning dangling image layers |
| `BP-05` | `[+]` | Rootless Podman host prep (`subuid`/`subgid`, low ports, `pasta`, native overlayfs) | `P07` (`containers/podman`) | Eliminates rootful daemon risk with explicit kernel/network boundaries |
| `BP-06` | `[+]` | Podman declarative Quadlets (`.container`/`.volume` -> systemd) | `P08` (`podman-quadlet`) | Replaces deprecated `generate systemd` with clean OS supervision |
| `BP-07` | `[+]` | WSL2 ext4 volumes/repos (avoid `/mnt/c` 9P) & `/etc/wsl.conf` `systemd=true` | `P10`, `P11` (`microsoft/WSL`) | Huge small-file I/O speedup and predictable per-distro DNS/mounts |
| `BP-08` | `[+]` | Ephemeral tool isolation via `wsl docker run --rm` + explicit volume mounts | `P11` (workspace rule) | Leaves zero stale containers or leaked host state on workstation |
| `BP-09` | `[+]` | Lima rootless Docker/Podman VM templates w/ explicit `DOCKER_HOST` socket | `P13` (`lima-vm/lima`) | Apache-2.0 open-source desktop VM alternative on macOS/Linux |
| `CP-01` | `[ ]` | Runtime selection: Docker Desktop vs Native WSL2 Engine vs Podman vs Lima | Section 2 matrix (`INV-036/01`) | Balance licensing cost, turnkey UX, rootless security, and OS target |
| `CP-02` | `[ ]` | `.wslconfig` memory/CPU/swap caps, `networkingMode=mirrored` & GPU passthrough | `P12` (`microsoft/WSL`) | Prevents `vmmemWSL` host starvation; opt into `mirrored` for VPN/LAN parity |
| `AP-01` | `[-]` | Baking build secrets into `ENV`/`ARG`/`COPY` image layers | `P14` (`moby/buildkit`) | Secrets remain recoverable in OCI history even after `rm` in a later `RUN` |
| `AP-02` | `[-]` | Rootless Podman `graphroot` on NFS/GPFS or `noexec`/`nodev` homedirs | `P09` (`rootless.md`) | User-namespace UID writes fail on NFS/GPFS and `noexec` blocks execution |
| `AP-03` | `[-]` | Mounting raw Docker socket into untrusted containers / running builds on `/mnt/c` | `P11` | Grants host-equivalent root compromise and cripples I/O via 9P translation |

---

## 3. Recommended Best Practices (`[+]`) & Conditional Patterns (`[ ]`)

### `[+]` BP-01: Reproducible BuildKit Builds (`P01`, `P02`)

- **Why Best Practice**: Use `--source-policy-file` to pin floating tags (`alpine:latest`) to immutable `sha256:` digests at build time without rewriting upstream Dockerfiles. Propagate `SOURCE_DATE_EPOCH` (from git commit time) with `rewrite-timestamp=true` for reproducible OCI digests, cache hits, and SBOM/SLSA provenance attestations.

### `[+]` BP-02: BuildKit Secret/Cache Mounts & Distroless Images (`P03`, `P04`, `P14`)

- **Why Best Practice**: Mount build-time credentials strictly with **`RUN --mount=type=secret`** and persist package caches outside layers with **`RUN --mount=type=cache,sharing=locked`**, landing the final binary inside a multi-stage distroless/slim image running as a non-root UID.

```dockerfile
# Original minimal BuildKit multi-stage snippet (no secrets baked into layers)
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN --mount=type=cache,target=/root/.nuget/packages \
    --mount=type=secret,id=nuget_pat,env=NUGET_PAT \
    dotnet publish -c Release -o /out

FROM mcr.microsoft.com/dotnet/aspnet:10.0-chiseled AS runtime
USER app
COPY --from=build /out /app
ENTRYPOINT ["dotnet", "/app/Service.dll"]
```

### `[+]` BP-03: Compose Health-Gated Dependencies & `init: true` (`P05`)

- **Why Best Practice**: Gate startup on `depends_on: { db: { condition: service_healthy } }` (`ServiceConditionHealthy`) instead of plain process start, set `init: true` for clean PID 1 signal forwarding/zombie reaping, and pass runtime secrets via Compose `secrets:`.

### `[+]` BP-04: Compose Watch (`P06`)

- **Why Best Practice**: Use `docker compose watch` (with `--prune` enabled by default) for inner-loop sync/rebuild without filling disk with dangling layers.

### `[+]` BP-05: Rootless Podman Host Prep (`P07`)

- **Why Best Practice**: Before running rootless Podman in prod/CI, provision `/etc/subuid` and `/etc/subgid` (65,536 ranges), verify Linux `>= 5.12` for native overlayfs, account for Podman 5's `pasta` loopback networking, and terminate low ports (`< 1024`) via reverse proxy or `net.ipv4.ip_unprivileged_port_start`.

### `[+]` BP-06: Podman Declarative Quadlets (`P08`)

- **Why Best Practice**: Replace deprecated `podman generate systemd` with declarative `.container` and `.volume` Quadlet files under `~/.config/containers/systemd` (rootless) or `/etc/containers/systemd/` (rootful), managed natively by `systemctl --user`.

### `[+]` BP-07: WSL2 Ext4 Volumes & `/etc/wsl.conf` (`P10`, `P11`)

- **Why Best Practice**: Keep source repositories, BuildKit caches, and container volumes on native **ext4** inside WSL2 -- never `/mnt/c` (DrvFs/9P overhead slows metadata/small-file I/O dramatically). Pin distro config cleanly in `/etc/wsl.conf` (`[boot] systemd=true`, `[network]`, `[automount]`).

### `[+]` BP-08: Ephemeral `wsl docker run --rm` Isolation (`P11`)

- **Why Best Practice**: Invoke isolated tool containers from Windows via `wsl docker run --rm` with explicit volume mounts so runs never leave persistent clutter or pollute host binaries.

### `[+]` BP-09: Lima Rootless VM Templates (`P13`)

- **Why Best Practice**: On macOS/Linux teams avoiding proprietary desktop licensing, use `lima-vm/lima` (`Apache-2.0`) templates (`docker.yaml`, `podman.yaml`, `k3s.yaml`) exposing explicit `DOCKER_HOST=unix://{{.Dir}}/sock/docker.sock` sockets.

### `[ ]` CP-01: Local Runtime Selection (`INV-036/01` Matrix)

- **Apply Only When**: Picking per-org defaults -- **Docker Desktop** (turnkey Windows/macOS UX; check commercial license threshold), **Native Docker Engine in WSL2** (`Apache-2.0`, zero Desktop license), **Rootless Podman** (security-sensitive Linux/CI/systemd), **Lima/Rancher Desktop** (`Apache-2.0` macOS/Linux VM).

### `[ ]` CP-02: `.wslconfig` Caps, `mirrored` Mode & GPU Passthrough (`P12`)

- **Apply Only When**: Tuning WSL2 hosts -- cap `memory=`/`swap=`/`processors=` in `%USERPROFILE%\.wslconfig` to prevent `vmmemWSL` starving Windows. Enable `networkingMode=mirrored` when localhost/VPN/LAN parity beats legacy NAT isolation. WSL2 CUDA/DirectML GPU passthrough supports local AI workloads (`INV-023/03`).

```ini
# Original minimal %USERPROFILE%\.wslconfig snippet
[wsl2]
memory=16GB
swap=4GB
networkingMode=mirrored
```

---

## 4. Non-Best-Practices & Anti-Patterns (`[-]`)

### `[-]` AP-01: Baking Secrets Into OCI Image Layers (`P14`)

- **What It Looks Like**: Passing tokens via `ARG`/`ENV`/`COPY` and running `rm` in a later `RUN`.
- **Why It Is a Bad Practice**: Deleted files remain fully recoverable inside earlier OCI layer tarballs and image history.
- **Replace With**: `RUN --mount=type=secret` (`BP-02`) and runtime secret injection (`INV-023/01`).

### `[-]` AP-02: Rootless Podman on NFS/GPFS or `noexec` Homedirs (`P09`)

- **What It Looks Like**: Leaving Podman `graphroot` on network filesystems or `noexec`/`nodev` mounts.
- **Why It Is a Bad Practice**: User-namespace UID writes fail on NFS/GPFS, and `noexec` blocks container execution.
- **Replace With**: Move `graphroot` to local writable ext4/XFS without `noexec`/`nodev`.

### `[-]` AP-03: Raw Docker Socket Mounts & `/mnt/c` Hot Volumes (`P11`)

- **What It Looks Like**: Mounting `/var/run/docker.sock` into untrusted containers or running `npm`/`dotnet`/BuildKit I/O directly on `/mnt/c`.
- **Why It Is a Bad Practice**: Docker socket access equals host root privilege escalation; `/mnt/c` 9P translation degrades builds severely.
- **Replace With**: Least-privilege rootless execution (`BP-05`), explicit volume mounts (`BP-08`), and ext4 workspace paths (`BP-07`).

---

## 5. Production Hardening & Review Checklist

- [ ] BuildKit pins tags via `--source-policy-file`, sets `SOURCE_DATE_EPOCH`, and emits SBOM/provenance (`BP-01`).
- [ ] Zero credentials in `ENV`/`ARG`/`COPY`; all builds use `--mount=type=secret` + multi-stage distroless (`BP-02`, `AP-01`).
- [ ] Compose uses `condition: service_healthy`, `init: true`, and `secrets:` (`BP-03`).
- [ ] Rootless Podman uses local ext4/XFS `graphroot`, provisioned `subuid`/`subgid`, and Quadlets (`BP-05`, `BP-06`, `AP-02`).
- Upstream provenance: `BP-07`, `BP-08`, `CP-02`, `AP-03`

---

## 6. Source Citations

- Justification rubric: [methodology.md](../../methodology.md)
- Primary static research (`P01`--`P14`): `INV-036/01`
- Cross-linked docs:
  - [local-onprem-testing-and-emulators.md](../../cloud-iac/providers-iac-emulators/local-onprem-testing-and-emulators.md)
  - [vms-containers-k8s-serverless-and-sdlc-gitops.md](../../architecture/solution-and-backend/vms-containers-k8s-serverless-and-sdlc-gitops.md)
- Upstream provenance: `docker/compose @ 051fa5e`, `moby/buildkit @ be33587`, `containers/podman @ cbf0d1e`, `microsoft/WSL @ 99a6660`, `lima-vm/lima @ 9fd3c11`
