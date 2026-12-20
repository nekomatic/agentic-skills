# LXC/Incus System Containers & Kubernetes Day-2

- **Domain**: `containers-wsl-k8s-and-lxc` (`INV-036`, Doc 2/2 -- **Stage 4 Skills Deferred**: knowledge + examples only)
- **Target Scope**: `Incus`/`LXC` system containers (`idmap`, AppArmor/seccomp, ZFS/Btrfs/LVM thinpool snapshots, bridge/macvlan/OVN), `Helm`, `Kustomize`, `Gateway API v1`, Pod Security Standards `restricted`, StatefulSets/CSI, and `NetworkPolicy`
- **Side**: Infrastructure / Platform / Homelab / Cluster Operations
- **Justification Rubric**: [`../methodology.md`](../../methodology.md)
- **Primary Evidence**: `INV-036/02`: INV-036 Slice 2: LXC/Incus & Kubernetes Day-2 (`P01`--`P14`)
- **Upstream Cross-References**: Subject G `INV-024/02`, [`vms-containers-k8s-serverless-and-sdlc-gitops.md`](../../architecture/solution-and-backend/vms-containers-k8s-serverless-and-sdlc-gitops.md)

---

## 1. Context & When to Apply

System containers (`Incus`/`LXC`) provide persistent OS-style environments with instant copy-on-write snapshots for homelabs, edge hosts, and isolated CI sandboxes, while Kubernetes Day-2 operations rely on repeatable `Helm` releases, immutable `Kustomize` overlays, role-oriented `Gateway API v1` routing, and admission-level pod/network isolation.

**License Hygiene Note**: All four inspected upstream repos (`lxc/incus @ f80a004`, `helm/helm @ c2ea120`, `kubernetes-sigs/kustomize @ 452b07d`, `kubernetes-sigs/gateway-api @ 99a47c3`) are **`Apache-2.0`**. `lxc/incus` replaced `LGPL-2.1` `lxc/lxc` (which was **not** cloned; zero verbatim copy). All snippets below are minimal, **original**, license-clean illustrations. Stage 4 skills remain **deferred**.

---

## 2. Decision & Justification Matrix ([+] vs. [ ] vs. [-])

| ID | Status | Pattern / Decision | Evidence (`INV-036/02`) | 5-Pillar Rationale Summary |
|---|---|---|---|---|
| `BP-01` | `[+]` | Storage-native CoW snapshots (`ZFS`/`Btrfs`/`LVM` thinpool/`Ceph RBD`) | `P01` | Instant pre-upgrade rollback points, disk quotas, and space-efficient CI clone templates. |
| `BP-02` | `[+]` | Unprivileged LXC UID/GID `idmap`, AppArmor/seccomp & segmented networking | `P02` | Maps container root to unprivileged host UID; pairs with `bridge`/`macvlan`/`OVN` isolation. |
| `BP-03` | `[+]` | `Helm` `--atomic`/`--wait`/`WaitForJobs`, values schema & OCI chart digests | `P04` | Fails fast with automatic rollback so broken partial releases never linger silently. |
| `BP-04` | `[+]` | `Kustomize` unified `patches:` & reusable `components:` | `P05` | Drops deprecated `PatchesStrategicMerge`/`JSONPatches` for uniform, future-proof overlays. |
| `BP-05` | `[+]` | Content-hashed `ConfigMap`/`Secret` generators (`DisableNameSuffixHash: false`) | `P06` | Forces immutable rollouts and automatic Deployment restarts/rollbacks on config edits. |
| `BP-06` | `[+]` | Role-oriented `Gateway API v1` & scoped `AllowedRoutes` listeners | `P07`, `P08` | Separates infra/ops/app RBAC and stops arbitrary namespaces from hijacking hostnames. |
| `BP-07` | `[+]` | Pod Security Standards `restricted` & default-deny `NetworkPolicy` | `P09` | Enforces non-root, dropped `ALL`, seccomp, RO rootfs, and east-west pod firewalling. |
| `BP-08` | `[+]` | StatefulSet PVC `Retain` policy & verified pre-upgrade snapshots | `P10` | Protects critical databases from destructive PVC deletion on scale-in or mistake. |
| `CP-01` | `[ ]` | Scoped `security.nesting=true` for Docker/K8s inside unprivileged LXC | `P03` | Isolated CI/homelab nesting without `security.privileged=true`; avoid on shared hosts. |
| `CP-02` | `[ ]` | `Helm` vs `Kustomize` vs combined GitOps pipeline | `P11` | `Helm` for third-party packages; `Kustomize` for internal env overlays; combine in GitOps. |
| `CP-03` | `[ ]` | LXC/Incus vs OCI containers vs KVM/Firecracker selection | `P12`, Sec 2 | Pick by lifecycle & threat model (persistent OS vs stateless microservice vs multi-tenant VM). |
| `AP-01` | `[-]` | Privileged LXC (`security.privileged=true`) & plain `Directory` backends | `P13` | Maps UID `0` to host root and forfeits CoW snapshots and disk quotas. |
| `AP-02` | `[-]` | Disabling `Kustomize` hash suffixes & non-atomic `Helm` upgrades | `P14` | Leaves pods running stale config and masks broken deploys behind green CI. |
| `AP-03` | `[-]` | Unrestricted `Gateway` `AllowedRoutes: All` & legacy Ingress annotation sprawl | `P07`, `P08`, `P14` | Lets any namespace hijack production hostnames and hides config in brittle annotations. |

---

## 3. Recommended Best Practices ([+]) & Conditional Patterns ([ ])

### `BP-01`: Storage-Native Copy-on-Write Snapshots (`Incus`) `[+]`
- **Evidence**: `INV-036/02` `P01` (`lxc/incus @ f80a004`, `storage_drivers.md`).
- **Why Best Practice**: Back Incus pools with `ZFS` (including `zfs.delegate`), `Btrfs`, `LVM` thinpool, or `Ceph RBD` rather than plain `Directory`. Grants instant pre-upgrade rollback snapshots, strict per-instance quotas, and fast CI clone templates.
- **Why Not Alternatives**: Plain `Directory` storage lacks CoW snapshots, cloning efficiency, and reliable quotas (see `AP-01`).

### `BP-02`: Unprivileged LXC `idmap`, AppArmor/Seccomp & Segmented Networking `[+]`
- **Evidence**: `INV-036/02` `P02`.
- **Why Best Practice**: Always run LXC/Incus containers unprivileged so container UID `0` maps to a non-root host UID range. Layer AppArmor/seccomp profiles, reproducible `cloud-init` specs, and explicit `bridge`/`macvlan`/`OVN` segmentation.
- **Why Not Alternatives**: Privileged LXC turns container-root compromises into immediate host-root compromises (see `AP-01`).

### `BP-03`: `Helm` Atomic Rollback, `WaitForJobs` & OCI Chart Validation `[+]`
- **Evidence**: `INV-036/02` `P04` (`helm/helm @ c2ea120`, `install.go`, `upgrade.go`, `rollback.go`).
- **Why Best Practice**: Automate releases with `--atomic` (`RollbackOnFailure`), `--wait` (`WaitStrategy` / `WaitForJobs`), `CleanupOnFail` on rollback, `values.schema.json` input validation, and digest-pinned OCI charts.
- **Why Not Alternatives**: Non-atomic fire-and-forget upgrades leave half-broken pods running behind green CI status (see `AP-02`).

### `BP-04`: `Kustomize` Unified `patches:` & Reusable `components:` `[+]`
- **Evidence**: `INV-036/02` `P05` (`kubernetes-sigs/kustomize @ 452b07d`, `kustomization.go`).
- **Why Best Practice**: Standardize overlays on the unified `patches:` field and reusable `components:` rather than deprecated `PatchesStrategicMerge` / `JSONPatches`.
- **Why Not Alternatives**: Deprecated patch fields drift across tooling versions and complicate overlay reviews.

### `BP-05`: Content-Hashed `ConfigMap`/`Secret` Generators `[+]`
- **Evidence**: `INV-036/02` `P06` (`kubernetes-sigs/kustomize @ 452b07d`, `generatoroptions.go`).
- **Why Best Practice**: Keep `DisableNameSuffixHash: false` (default) so every config/secret change produces a new immutable object name, automatically triggering rolling Deployment updates and clean rollbacks.
- **Why Not Alternatives**: Disabling hash suffixes leaves running pods stale against edited configs (see `AP-02`).

### `BP-06`: Role-Oriented `Gateway API v1` & Scoped `AllowedRoutes` `[+]`
- **Evidence**: `INV-036/02` `P07`, `P08` (`kubernetes-sigs/gateway-api @ 99a47c3`).
- **Why Best Practice**: Separate `GatewayClass` (infra provider), `Gateway` (cluster operator), and `HTTPRoute` (app developer). Restrict listener `AllowedRoutes` to explicit label-selected namespaces (`Selector`).
- **Why Not Alternatives**: Legacy Ingress annotation sprawl couples teams and `AllowedRoutes: All` enables cross-namespace hostname hijacking (see `AP-03`).

```yaml
# Original illustrative Gateway listener excerpt restricting route attachment
allowedRoutes:
  namespaces:
    from: Selector
    selector:
      matchLabels:
        gateway-access: public-web
```

### `BP-07`: Pod Security Standards `restricted` & Default-Deny `NetworkPolicy` `[+]`
- **Evidence**: `INV-036/02` `P09`; Subject G [`vms-containers-k8s-serverless-and-sdlc-gitops.md`](../../architecture/solution-and-backend/vms-containers-k8s-serverless-and-sdlc-gitops.md).
- **Why Best Practice**: Enforce the `restricted` Pod Security Standard (non-root, drop `ALL` capabilities, `RuntimeDefault` seccomp, no privilege escalation, RO rootfs) plus default-deny ingress/egress `NetworkPolicy` with explicit allow rules in every production namespace.
- **Why Not Alternatives**: Flat cluster networks let any compromised pod pivot laterally across every namespace.

### `BP-08`: StatefulSet PVC `Retain` Policy & Verified Snapshots `[+]`
- **Evidence**: `INV-036/02` `P10`.
- **Why Best Practice**: Set `persistentVolumeClaimRetentionPolicy` to `Retain` for critical databases and take verified volume snapshots before schema or chart upgrades.
- **Why Not Alternatives**: Destructive `Delete` retention turns accidental StatefulSet edits into permanent data loss.

### `CP-01`: Scoped `security.nesting=true` Inside Unprivileged LXC `[ ]`
- **Evidence**: `INV-036/02` `P03`.
- **Apply Only When**: Running isolated CI runners or homelab Docker/K8s stacks inside unprivileged LXC where nested KVM is unavailable.
- **Do NOT Apply When**: Combining nesting with `security.privileged=true` on shared multi-tenant hosts.
- **Why Conditional**: Enables nested containerization while keeping host UID mapping intact, though it slightly widens kernel syscall surface.

### `CP-02`: `Helm` vs `Kustomize` vs Combined GitOps Pipeline `[ ]`
- **Evidence**: `INV-036/02` `P11`.
- **Apply Only When**: Use `Helm` for packaged third-party apps; use `Kustomize` for template-free internal environment overlays; combine both via Helm post-renderers or `Argo CD`/`Flux`.
- **Do NOT Apply When**: Forking upstream Helm charts solely to tweak two replica counts.
- **Why Conditional**: Balances upstream chart reuse against clean diffable internal overlays.

### `CP-03`: LXC/Incus vs OCI vs KVM/Firecracker Selection `[ ]`
- **Evidence**: `INV-036/02` `P12`, Sec 2.
- **Apply Only When**: Pick **LXC/Incus** for persistent OS daemons/homelab/CI density, **OCI** for immutable stateless microservices, and **KVM/Firecracker** when untrusted multi-tenant kernel isolation is required.
- **Do NOT Apply When**: Treating shared-kernel LXC/OCI as equivalent to hardware-virtualized isolation for hostile code.
- **Why Conditional**: Trades boot/density/snapshot ergonomics against kernel isolation boundary.

---

## 4. Non-Best-Practices & Anti-Patterns ([-])

### `AP-01`: Privileged LXC & Plain `Directory` Storage Backends `[-]`
- **Evidence**: `INV-036/02` `P13`.
- **What It Looks Like**: Setting `security.privileged=true` or storing production Incus instances on plain `Directory` pools.
- **Why It Is a Bad Practice**: Container root equals host root, and plain directories lack CoW snapshots, cloning, and quotas.
- **Replace With**: Unprivileged `idmap` + AppArmor/seccomp (`BP-02`) and ZFS/Btrfs/LVM thinpool/Ceph RBD pools (`BP-01`).

### `AP-02`: Disabling `Kustomize` Hash Suffixes & Non-Atomic `Helm` Upgrades `[-]`
- **Evidence**: `INV-036/02` `P14`.
- **What It Looks Like**: Setting `DisableNameSuffixHash: true` or running `helm upgrade` without `--wait`/`--atomic` in CI.
- **Why It Is a Bad Practice**: Pods keep stale configuration until manually restarted, and failed rollouts report green CI.
- **Replace With**: Keep hash suffixes enabled (`BP-05`) and enforce `--atomic`/`--wait`/`WaitForJobs` (`BP-03`).

### `AP-03`: Unrestricted `Gateway` `AllowedRoutes: All` & Ingress Annotation Sprawl `[-]`
- **Evidence**: `INV-036/02` `P07`, `P08`, `P14`.
- **What It Looks Like**: Configuring production `Gateway` listeners with `namespaces.from: All` or encoding routing policy in vendor-specific Ingress annotations.
- **Why It Is a Bad Practice**: Any namespace can attach routes to shared production hostnames, violating least-privilege RBAC.
- **Replace With**: Role-oriented `Gateway API v1` with `Selector`-scoped `AllowedRoutes` (`BP-06`).

---

## 5. Production Hardening & Review Checklist

- [ ] Incus/LXC instances run unprivileged (`idmap`), layered with AppArmor/seccomp and segmented networking (`BP-02`, `AP-01`).
- [ ] Incus storage pools use ZFS/Btrfs/LVM thinpool/Ceph RBD for snapshots and quotas (`BP-01`).
- [ ] Automated `Helm` releases use `--atomic`, `--wait`, `WaitForJobs`, `values.schema.json`, and digest-pinned OCI charts (`BP-03`, `AP-02`).
- [ ] `Kustomize` uses unified `patches:` and keeps `DisableNameSuffixHash: false` (`BP-04`, `BP-05`, `AP-02`).
- [ ] `Gateway API v1` listeners restrict `AllowedRoutes` to explicit label-selected namespaces (`BP-06`, `AP-03`).
- [ ] Production namespaces enforce Pod Security Standards `restricted` and default-deny `NetworkPolicy` (`BP-07`).
- [ ] Critical StatefulSets set PVC retention to `Retain` and verify snapshots pre-upgrade (`BP-08`).

---

## 6. Source Citations

- [`../methodology.md`](../../methodology.md) -- Stage 3 5-Pillar Justification Rubric, classification criteria, and layout.
- `INV-036/02` (`02-lxc-incus-and-kubernetes-day2.md`) -- Attributed patterns `P01`--`P14` (`lxc/incus`, `helm`, `kustomize`, `gateway-api`).
- `INV-024/02` (`02-vms-containers-k8s-serverless-and-sdlc-gitops.md`) & [`../solution-and-backend-architecture/vms-containers-k8s-serverless-and-sdlc-gitops.md`](../../architecture/solution-and-backend/vms-containers-k8s-serverless-and-sdlc-gitops.md) -- Subject G compute/GitOps baselines.
