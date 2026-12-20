# VMs, Containers, Kubernetes, Serverless & SDLC/GitOps

- **Domain**: `solution-and-backend-architecture` (Subject G, Doc 2/3 -- **Stage 4 Skills Deferred**: knowledge + examples only)
- **Target Scope**: Compute/deployment spectrum (bare-metal, VMs/Firecracker, LXC, OCI containers, Kubernetes Operators, serverless), GitOps (`Argo CD`, `Flux v2`), `Knative Serving`, `Kubebuilder`, OCI runtime security, and DevSecOps/MLOps supply-chain controls (SBOM, SLSA, Sigstore)
- **Side**: Platform / DevSecOps / Runtime / CI-CD
- **Justification Rubric**: [`../methodology.md`](../../methodology.md)
- **Primary Evidence**: `INV-024/02`: INV-024 Slice 2: VMs, Containers, K8s, Serverless & SDLC/GitOps (`P01`--`P14`)
- **Upstream Cross-References**: Subject D [`ai-ml-dl-genai-and-mlops-pipelines.md`](../../ai-ml/pipelines-protocols-hosting/ai-ml-dl-genai-and-mlops-pipelines.md); Subject F [`iac-state-secrets-and-zero-trust.md`](../../cloud-iac/providers-iac-emulators/iac-state-secrets-and-zero-trust.md), [`multi-cloud-niche-providers-and-ha.md`](../../cloud-iac/providers-iac-emulators/multi-cloud-niche-providers-and-ha.md), [`local-onprem-testing-and-emulators.md`](../../cloud-iac/providers-iac-emulators/local-onprem-testing-and-emulators.md)

---

## 1. Context & When to Apply

Selecting a deployment substrate trades isolation boundary, cold-start latency, portability, and ops burden. Across the spectrum -- bare-metal, KVM/Firecracker microVMs, LXC system containers, OCI containers, Kubernetes Operators, and managed serverless (`Lambda`, `Container Apps`, `Cloud Run`, `Workers`) -- production reliability depends on pull-based GitOps reconciliation, immutable supply chains, hardened OCI specs, and focused controller boundaries.

Apply this guidance when designing or auditing:
- Container runtime hardening (`root.readonly`, `seccomp`, `maskedPaths`, `readonlyPaths`, rootless UIDs).
- Pull-based GitOps pipelines (`Argo CD`, `Flux v2`), auto-prune guardrails, and ordered sync hooks.
- Custom Kubernetes operators (`Kubebuilder`), `Knative Serving` scale-to-zero, or serverless platform selection.
- SDLC/DevSecOps/MLOps artifact signing, SBOM, SLSA provenance, and progressive delivery.

**License & Scope Hygiene**: All five inspected upstream repos (`argoproj/argo-cd @ 2b6260d`, `fluxcd/flux2 @ 6aedc27`, `knative/serving @ 046c47c`, `kubernetes-sigs/kubebuilder @ dacc64e`, `opencontainers/runtime-spec @ daf62c3`) are **Apache-2.0**. All snippets below are minimal, **original**, license-clean illustrations. Subject G remains **deferred** for Stage 4 deliverable skills.

---

## 2. Decision & Justification Matrix ([+] vs. [ ] vs. [-])

| ID | Status | Pattern / Decision | Evidence (`INV-024/02`) | 5-Pillar Rationale Summary |
|---|---|---|---|---|
| `BP-01` | `[+]` | Pull-based GitOps reconciliation decoupling CI from cluster-admin creds | `P01` | CI commits to Git instead of holding persistent API-server admin keys; shrinks compromise blast radius with full audit trail. |
| `BP-02` | `[+]` | Safe-by-default auto-prune opt-in & explicit `enabled` toggle policy | `P02` | Stops mass deletions during partial Git refactors; policy-as-code checks guard against `enabled: null` activating sync. |
| `BP-03` | `[+]` | Ordered deployment phases & hooks (`PreSync`, `Sync`, `PostSync`, `SyncFail`) | `P03` | Runs DB migrations, smoke checks, and alerts declaratively after `Healthy` status instead of fragile imperative scripts. |
| `BP-04` | `[+]` | Composable GitOps Toolkit, OCI artifacts & SBOM/SLSA L3/Sigstore supply chain | `P04`, `P10` | Binds source commits to digest-pinned signed OCI artifacts verified at admission time (reused for MLOps promotion). |
| `BP-05` | `[+]` | Hardened OCI runtime (`root.readonly: true`, `seccomp`, `maskedPaths`, `readonlyPaths`) | `P05`, `P06` | Minimizes shared-kernel attack surface alongside rootless UIDs and dropped Linux capabilities. |
| `BP-06` | `[+]` | Single-CRD controller SRP & standardized `Status.Conditions` | `P07`, `P08` | Isolates failures per Kind, enables independent leader-elected testing (`envtest`), and integrates with `kstatus`/GitOps health. |
| `BP-07` | `[+]` | Request-aware scale-to-zero (`activator`/`autoscaler`) & progressive delivery | `P09`, `P11` | Portable concurrency-driven scaling plus trunk-based canary/blue-green/flag rollouts tied to automated SLO rollback. |
| `CP-01` | `[ ]` | Self-hosted Kubernetes Operators / Knative vs managed serverless | `P12`, Sec 2--3 | Reserve custom operators for complex stateful lifecycles; default stateless apps to managed serverless/containers. |
| `AP-01` | `[-]` | Mutable `:latest` tags, privileged writable containers & push-admin CI | `P13` | Breaks supply-chain integrity, widens shared-kernel escapes, and gives compromised CI full cluster takeover. |
| `AP-02` | `[-]` | God-controller operators & unchecked auto-prune drift loops | `P14` | Creates cross-CRD race/failure cascades and enables mass accidental deletion from misconfigured root apps. |

---

## 3. Recommended Best Practices ([+]) & Conditional Patterns ([ ])

### `BP-01`: Pull-Based GitOps Reconciliation Decoupling CI From Cluster-Admin Creds `[+]`
- **Evidence**: `INV-024/02` `P01` (`argoproj/argo-cd @ 2b6260d`, `docs/user-guide/auto_sync.md`); Subject F [`iac-state-secrets-and-zero-trust.md`](../../cloud-iac/providers-iac-emulators/iac-state-secrets-and-zero-trust.md).
- **Why Best Practice**:
  1. *Correctness*: Continuous reconciliation eliminates configuration drift between declared Git/OCI state and live clusters.
  2. *Security*: CI runners push signed manifests/digests to Git or OCI registries instead of holding persistent cluster-admin kubeconfigs.
  3. *Performance*: Event-driven/polling controllers reconcile deltas cleanly inside the cluster control plane.
  4. *Maintainability*: Every production change maps to a reviewable Git commit with trivial `git revert` rollback.
  5. *Cost/Licensing*: Standardizes multi-cluster fleet governance (`Apache-2.0`).
- **Why Not Alternatives**: Push-based CI with admin tokens turns any compromised CI dependency into immediate cluster takeover (see `AP-01`).

### `BP-02`: Safe-By-Default Auto-Prune Opt-In & Explicit `enabled` Toggle Policy `[+]`
- **Evidence**: `INV-024/02` `P02` (`argoproj/argo-cd @ 2b6260d`, `docs/user-guide/auto_sync.md`).
- **Why Best Practice**:
  1. *Correctness*: Automated sync must **not** delete live resources absent from Git unless `prune: true` is explicitly opted in for that scoped application.
  2. *Security*: Note the subtle toggle rule: `spec.syncPolicy.automated.enabled: false` disables sync while preserving sub-flags, whereas **`enabled: null` defaults to active**. Enforce explicit boolean values in policy-as-code admissions.
  3. *Performance*: Avoids destructive delete/recreate thrash during partial branch refactors.
  4. *Maintainability*: Explicit opt-in communicates deletion authority directly in code review.
  5. *Cost/Licensing*: Prevents catastrophic downtime from accidental stateful resource removal.
- **Why Not Alternatives**: Unconditional auto-prune on root `ApplicationSet` templates risks wiping production namespaces in seconds (see `AP-02`).

### `BP-03`: Declarative Ordered Sync Phases & Hooks `[+]`
- **Evidence**: `INV-024/02` `P03` (`argoproj/argo-cd @ 2b6260d`, `docs/user-guide/sync-waves.md`).
- **Why Best Practice**:
  1. *Correctness*: Executes `PreSync` (schema migrations / precondition checks), `Sync` (ordered waves), `PostSync` (smoke tests only after resources report `Healthy`), and `SyncFail` (alerting/rollback hooks) deterministically.
  2. *Security*: Hook Jobs run with minimal scoped ServiceAccounts rather than broad deploy credentials.
  3. *Performance*: Parallelizes independent resources within a wave while respecting dependencies across waves.
  4. *Maintainability*: Replaces fragile shell-scripted release choreography with declarative YAML manifests.
  5. *Cost/Licensing*: Reduces failed-deploy rollback duration.
- **Why Not Alternatives**: Unordered apply bursts race schema migrations against new pod rollouts.

### `BP-04`: Composable GitOps Toolkit, OCI Artifacts & Supply-Chain Security `[+]`
- **Evidence**: `INV-024/02` `P04`, `P10` (`fluxcd/flux2 @ 6aedc27`, `README.md`, `.scorecard.yml`); Subject D [`ai-ml-dl-genai-and-mlops-pipelines.md`](../../ai-ml/pipelines-protocols-hosting/ai-ml-dl-genai-and-mlops-pipelines.md).
- **Why Best Practice**:
  1. *Correctness*: Pins immutable OCI `@sha256:...` digests rather than mutable tags for both container images and GitOps config artifacts.
  2. *Security*: Binds source commits to artifacts via **SPDX/CycloneDX SBOMs**, **SLSA Level 3 build provenance**, and keyless OIDC **Sigstore/Cosign** signatures verified by admission controllers.
  3. *Performance*: Distributing manifests as OCI artifacts leverages registry caching and avoids monolithic Git monorepo cloning on reconcilers.
  4. *Maintainability*: Reuses the exact same signed promotion pipeline for microservices and MLOps model bundles.
  5. *Cost/Licensing*: Composable `Apache-2.0` CNCF building blocks with OpenSSF Scorecard rigor.
- **Why Not Alternatives**: Mutable tags (`:latest`, `:main`) defeat reproducibility and allow silent upstream image tampering (see `AP-01`).

### `BP-05`: Hardened OCI Runtime (`root.readonly`, `seccomp`, `maskedPaths`, `readonlyPaths`) `[+]`
- **Evidence**: `INV-024/02` `P05`, `P06` (`opencontainers/runtime-spec @ daf62c3`, `config.md`, `config-linux.md`).
- **Why Best Practice**:
  1. *Correctness*: Because OCI defaults `root.readonly` to `false` for compatibility, production specs **must explicitly set `readonly: true`** and mount narrow `tmpfs`/ephemeral scratch volumes only where needed.
  2. *Security*: Pairs immutable rootfs and rootless UIDs with `seccomp` syscall filtering, `maskedPaths` (hiding sensitive `/proc`/`/sys` files), and `readonlyPaths` (blocking pseudo-filesystem writes) to contain shared-kernel escapes.
  3. *Performance*: Minimal runtime overhead; `tmpfs` scratch avoids overlayfs copy-on-write stalls.
  4. *Maintainability*: Standardized declarative baseline enforceable uniformly via Pod Security Admission / OPA / Kyverno.
  5. *Cost/Licensing*: Cuts incident blast radius on shared-kernel OCI hosts (note: for truly untrusted multi-tenant code, step up to Firecracker microVMs or gVisor per Sec 2).
- **Why Not Alternatives**: Writable privileged containers let RCE payloads persist binaries, modify configs, and probe kernel internals (see `AP-01`).

```json
{
  "root": { "path": "rootfs", "readonly": true },
  "linux": {
    "maskedPaths": ["/proc/kcore", "/proc/latency_stats", "/sys/firmware"],
    "readonlyPaths": ["/proc/bus", "/proc/fs", "/proc/sys"],
    "seccomp": { "defaultAction": "SCMP_ACT_ERRNO", "syscalls": [] }
  }
}
```

### `BP-06`: Kubebuilder Single-CRD Controller SRP & Standardized `Status.Conditions` `[+]`
- **Evidence**: `INV-024/02` `P07`, `P08` (`kubernetes-sigs/kubebuilder @ dacc64e`, `good-practices.md`).
- **Why Best Practice**:
  1. *Correctness*: One controller reconciles one CRD Kind, isolating failure domains, leader-election state, and retry backoffs. Exposing standardized `Status.Conditions` (not ad-hoc booleans or free-form strings) aligns natively with `kstatus`, `Argo CD` health checks, and `Flux`.
  2. *Security*: Scopes each controller's RBAC to only the resources its Kind genuinely needs.
  3. *Performance*: Eliminates cross-CRD workqueue contention inside a single monolithic event loop.
  4. *Maintainability*: Simplifies controller unit/integration testing (`envtest`).
  5. *Cost/Licensing*: Reduces operator outage blast radius (`Apache-2.0`).
- **Why Not Alternatives**: Monolithic `install_all_controller.go` god-controllers couple unrelated CRDs into cascading failure storms (see `AP-02`).

### `BP-07`: Request-Aware Scale-to-Zero & Trunk-Based Progressive Delivery `[+]`
- **Evidence**: `INV-024/02` `P09`, `P11` (`knative/serving @ 046c47c`, `docs/scaling/SYSTEM.md`, `pkg/autoscaler/`; Subject D MLOps canary).
- **Why Best Practice**:
  1. *Correctness*: Knative cleanly splits request buffering/routing (`activator`) from sharded concurrency metrics (`autoscaler`), delivering reliable burst handling and scale-to-zero on standard Kubernetes.
  2. *Security*: Trunk-based delivery paired with feature flags, canary traffic shifting, or blue-green swaps shrinks change batch size and speeds security patch rollout.
  3. *Performance*: Reclaims idle compute on bursty APIs and ML inference endpoints while buffering cold-start requests safely.
  4. *Maintainability*: Automated rollback on SLO/error-budget regressions replaces risky big-bang release branches.
  5. *Cost/Licensing*: Balances utilization and availability identically for services and shadow/canary ML models.
- **Why Not Alternatives**: Long-lived release branches create merge-hell delays and batch too many untested changes into one cutover.

### `CP-01`: Self-Hosted Kubernetes Operators / Knative vs Managed Serverless `[ ]`
- **Evidence**: `INV-024/02` `P12`, Sec 2--3 (`knative/serving`, `kubebuilder`); Subject F [`multi-cloud-niche-providers-and-ha.md`](../../cloud-iac/providers-iac-emulators/multi-cloud-niche-providers-and-ha.md).
- **Apply Only When**:
  - **Custom K8s Operators / Knative**: genuinely complex stateful/domain lifecycle automation, regulatory on-prem sovereignty, or strict multi-cloud portability.
  - **Managed Serverless (`Lambda`, `Container Apps`, `Cloud Run`, `Workers`)**: stateless APIs, webhooks, bursty triggers, and teams prioritizing minimal ops overhead.
- **Do NOT Apply When**: Writing a bespoke K8s Operator purely to deploy a stateless CRUD service that `Cloud Run` or `Container Apps` runs with zero control-plane upgrades.
- **Why Conditional (5-Pillar Trade-Off)**: Trades multi-cloud portability and deep lifecycle control against CRD versioning, K8s upgrade toil, and on-call burden.

---

## 4. Non-Best-Practices & Anti-Patterns ([-])

### `AP-01`: Mutable `:latest` Tags, Privileged Writable Containers & Push-Admin CI `[-]`
- **Evidence**: `INV-024/02` `P13` (contrasted with `runtime-spec`, `argo-cd`, `flux2`).
- **What It Looks Like**: Deploying `:latest` without digest pinning/signatures, leaving `root.readonly: false` with no `seccomp`/`maskedPaths`, or storing persistent cluster-admin kubeconfigs in CI secrets.
- **Why It Is a Bad Practice**: Destroys reproducible rollbacks, widens container-escape impact on shared kernels, and turns any CI breach into full cluster compromise.
- **Replace With**: Digest-pinned, SBOM/SLSA/Sigstore-verified OCI artifacts (`BP-04`), hardened OCI configs (`BP-05`), and pull-based GitOps (`BP-01`).

### `AP-02`: God-Controller Operators & Unchecked Auto-Prune Drift Loops `[-]`
- **Evidence**: `INV-024/02` `P14` (`kubebuilder`, `argo-cd`).
- **What It Looks Like**: Reconciling unrelated CRDs in one `install_all_controller`, omitting `Status.Conditions`, or enabling unconditional `prune: true` (or overlooking `enabled: null` activating sync) on broad root `ApplicationSet` apps.
- **Why It Is a Bad Practice**: Spreads single-CRD bugs across the entire control plane and risks deleting healthy production resources during partial Git commits.
- **Replace With**: Single-CRD controller SRP with `Status.Conditions` (`BP-06`) and explicit, scoped auto-prune opt-in (`BP-02`).

---

## 5. Production Hardening & Review Checklist

- [ ] Clusters reconcile pull-based from Git/OCI (`Argo CD`/`Flux v2`) with zero cluster-admin kubeconfigs in CI (`BP-01`, `AP-01`).
- [ ] Auto-sync policies declare explicit boolean `enabled` (never `null`) and opt into `prune: true` narrowly per app (`BP-02`, `AP-02`).
- [ ] DB migrations and smoke checks run inside `PreSync`/`PostSync` hook phases with scoped ServiceAccounts (`BP-03`).
- [ ] Deployed artifacts are digest-pinned (`@sha256:...`) with SPDX/CycloneDX SBOM, SLSA provenance, and Sigstore admission checks (`BP-04`, `AP-01`).
- [ ] Production OCI specs explicitly set `root.readonly: true`, rootless UID, `seccomp`, `maskedPaths`, and `readonlyPaths` (`BP-05`).
- [ ] Untrusted multi-tenant workloads step up from shared-kernel OCI to Firecracker microVMs, gVisor, or V8 isolates (`CP-01`, Sec 2).
- [ ] Custom Kubernetes operators follow one-controller-per-Kind SRP and expose standard `Status.Conditions` (`BP-06`, `AP-02`).
- [ ] Releases use trunk-based progressive delivery (canary/blue-green/flags) tied to automated SLO rollback (`BP-07`).
- [ ] Inner-loop dev/test stays emulator-first per Subject F [`local-onprem-testing-and-emulators.md`](../../cloud-iac/providers-iac-emulators/local-onprem-testing-and-emulators.md).

---

## 6. Source Citations

- [`../methodology.md`](../../methodology.md) -- Stage 3 5-Pillar Justification Rubric, classification criteria, and layout.
- `INV-024/02` (`02-vms-containers-k8s-serverless-and-sdlc-gitops.md`) -- Attributed patterns `P01`--`P14` (`argo-cd`, `flux2`, `knative/serving`, `kubebuilder`, `opencontainers/runtime-spec`).
- [`../ai-ml-and-local-hosting/ai-ml-dl-genai-and-mlops-pipelines.md`](../../ai-ml/pipelines-protocols-hosting/ai-ml-dl-genai-and-mlops-pipelines.md) -- Subject D MLOps promotion and canary rollouts.
- [`../cloud-and-iac/iac-state-secrets-and-zero-trust.md`](../../cloud-iac/providers-iac-emulators/iac-state-secrets-and-zero-trust.md), [`../cloud-and-iac/multi-cloud-niche-providers-and-ha.md`](../../cloud-iac/providers-iac-emulators/multi-cloud-niche-providers-and-ha.md), & [`../cloud-and-iac/local-onprem-testing-and-emulators.md`](../../cloud-iac/providers-iac-emulators/local-onprem-testing-and-emulators.md) -- Subject F Zero-Trust, HA, and emulator baselines.
