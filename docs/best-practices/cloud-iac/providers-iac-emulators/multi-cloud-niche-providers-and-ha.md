# Multi-Cloud, Niche Providers & High Availability

- **Domain**: `cloud-and-iac` (Subject F, Doc 2/3 -- **Stage 4 Skills Deferred**: knowledge + examples only)
- **Target Scope**: Hyperscalers (**AWS, Azure, GCP**), niche/industry clouds (**Cloudflare `workerd`/R2/DO**, **Fly.io**, **Modal/CoreWeave/Lambda**, **Hetzner/OVHcloud/Scaleway**, **Equinix Metal**), edge runtime hardening, egress economics, and HA/DR topologies
- **Side**: Cloud / Edge Runtime / Distributed Architecture
- **Justification Rubric**: [`../methodology.md`](../../methodology.md)
- **Primary Evidence**: `INV-023/02`: INV-023 Slice 2: Multi-Cloud, Niche Providers & HA (`P01`--`P14`)
- **Upstream Cross-References**: Subject C [`c-cpp-and-rust-native.md`](../../c-cpp/core/c-cpp-native.md); Subject D [`cross-stack-and-local-cpu-npu-gpu-hosting.md`](../../ai-ml/pipelines-protocols-hosting/cross-stack-and-local-cpu-npu-gpu-hosting.md), [`ai-ml-dl-genai-and-mlops-pipelines.md`](../../ai-ml/pipelines-protocols-hosting/ai-ml-dl-genai-and-mlops-pipelines.md)

---

## 1. Context & When to Apply

Modern distributed systems rarely live entirely inside a single hyperscaler VM tier. Teams routinely combine hyperscaler IAM/VPC backbones (**AWS, Azure, GCP**) with edge V8-isolate runtimes (**Cloudflare `workerd`**), microVMs (**Fly.io**), elastic GPU clouds (**Modal, CoreWeave, Lambda**), sovereign EU providers (**Hetzner, OVHcloud, Scaleway**), or bare-metal interconnects (**Equinix Metal**).

Apply this guidance when designing or auditing:
- Provider selection across hyperscalers vs niche edge, sovereign EU, bare-metal, or GPU/AI clouds.
- Edge/isolate runtime hardening (`startup snapshots`, `SIGTERM` drain, unprivileged socket activation, native memory checks).
- Egress-aware data placement and HA/DR topologies (Multi-AZ, Active-Passive, Active-Active, Cell-Based).

**License & Scope Hygiene**: `cloudflare/workerd` (`main @ 12d79f4`) is **Apache-2.0**. All snippets below are minimal, **original**, license-clean illustrations. Subject F remains **deferred** for Stage 4 deliverable skills.

---

## 2. Decision & Justification Matrix ([+] vs. [ ] vs. [-])

| ID | Status | Pattern / Decision | Evidence (`INV-023/02`) | 5-Pillar Rationale Summary |
|---|---|---|---|---|
| `BP-01` | `[+]` | V8 startup snapshots rejecting stateful/host-bound bindings | `P01`, `P02` | Sub-ms isolate cold-starts while fail-closed checks stop keys, sockets, and tenant state from baking into snapshots. |
| `BP-02` | `[+]` | Bounded actor retry policy (`UserDefinedRetryPolicy` / `ActorRetryPolicy`) | `P03` | Caps retry count (`4` default, `10` max) and deadlines (`500ms--60s`) in one resolved policy to prevent retry storms. |
| `BP-03` | `[+]` | Graceful `SIGTERM` stateful handoff with `TimeoutStopSec` headroom | `P04` | Drains HTTP and hands off Durable Objects within `WORKERD_CLUSTER_STOP_TIMEOUT_MS` before orchestrator `SIGKILL`. |
| `BP-04` | `[+]` | Privileged socket activation & unprivileged runtime isolation | `P05` | `systemd` binds `80`/`443` and hands FDs to `nobody`/`nogroup` with `NoNewPrivileges=true` (zero `CAP_NET_BIND_SERVICE`). |
| `BP-05` | `[+]` | Release-enabled native runtime hardening (`kj_enable_irequire`, smart pointers) | `P06` + Subject C | Keeps bounds/null checks on in production and bans raw pointers in async/coroutine captures to block UAF. |
| `BP-06` | `[+]` | Single-threaded co-located actor state (`SQLite`) & `compatibility_date` pinning | `P07`, `P08` | Eliminates lock contention per key, forces opt-in read concurrency, and decouples security patches from API breaks. |
| `BP-07` | `[+]` | Egress-aware data placement, cell-based isolation & single-writer/quorum authority | `P09`, `P10`, `P11` | Controls egress TCO, bounds correlated failures to `1/N` cells, and prevents partition split-brain corruption. |
| `CP-01` | `[ ]` | Multi-cloud portability boundaries vs hyperscaler managed depth | `P12` | Standardize on OCI/Wasm/OTel/S3/data formats instead of lowest-common-denominator PaaS reimplementation. |
| `CP-02` | `[ ]` | Local/on-prem CPU/NPU/GPU vs specialized cloud GPU/AI hosting | `P13` + Subject D | Burst/train on GPU clouds; serve private/low-latency models locally with portable ONNX/GGUF/safetensors weights. |
| `AP-01` | `[-]` | Naive cross-cloud active-active writes without consensus/quorum | `P11`, `P14` | Dual writable databases silently diverge during network partitions without Raft/Paxos/CRDT/home-region ownership. |
| `AP-02` | `[-]` | Unbounded retry storms & missing `TimeoutStopSec` drain headroom | `P03`, `P04`, `P14` | Amplifies outages into cascading collapse and lets `SIGKILL` corrupt mid-flight actor handoffs. |
| `AP-03` | `[-]` | Baking ephemeral keys, socket handles, or tenant secrets into snapshots | `P02`, `P14` | Leaks credentials and stale host-bound state across isolates, tenants, and edge PoPs. |

---

## 3. Recommended Best Practices ([+]) & Conditional Patterns ([ ])

### `BP-01`: V8 Startup Snapshots Rejecting Stateful/Host-Bound Bindings `[+]`
- **Evidence**: `INV-023/02` `P01`, `P02` (`cloudflare/workerd @ 12d79f4`, `docs/startup-snapshot.md`).
- **Why Best Practice**:
  1. *Correctness*: Evaluates module graphs once in a throwaway zygote isolate while explicitly rejecting non-transferable bindings (`cryptoKey`, `memoryCache`, `Hyperdrive` virtual-host wrappers) before snapshot serialization.
  2. *Security*: Fail-closed boundary guarantees ephemeral keys, sockets, and tenant secrets never leak across restored isolates or PoPs (see `AP-03`).
  3. *Performance*: Sub-millisecond cold-start restoration enables far higher multi-tenant compute density than container-per-tenant models.
  4. *Maintainability*: Keeps snapshot eligibility declarative and testable inside the runtime binding layer.
  5. *Cost/Licensing*: Cuts idle memory and cold-start compute waste (`Apache-2.0`).
- **Why Not Alternatives**: Allowing arbitrary bindings inside snapshots causes cross-tenant data leakage and stale descriptor crashes.

### `BP-02`: Bounded Actor Retry Policy (`UserDefinedRetryPolicy` / `ActorRetryPolicy`) `[+]`
- **Evidence**: `INV-023/02` `P03` (`cloudflare/workerd @ 12d79f4`, `src/workerd/api/actor-call-retry.h`).
- **Why Best Practice**:
  1. *Correctness*: Normalizes caller retry settings once into a resolved runtime policy (`DEFAULT_MAX_RETRIES = 4`, `MAX_CONFIGURABLE_RETRIES = 10`, timeout `500ms--60s`, default `10s`).
  2. *Security*: Prevents accidental or adversarial unbounded retries from causing self-inflicted DoS.
  3. *Performance*: Caps tail-latency amplification and queue buildup during partial outages.
  4. *Maintainability*: Downstream actor code reads only `maxAttempts()` and `timeout()` -- zero duplicated retry knobs.
  5. *Cost/Licensing*: Limits retry-induced compute and egress billing spikes.
- **Why Not Alternatives**: Scatter-shot infinite or un-budgeted client retries escalate transient blips into fleet-wide brownouts (see `AP-02`).

```cpp
// Original illustrative example: single clamped retry policy resolved at boundary
struct BoundedRetryPolicy {
    int max_attempts = 4;          // Clamped to [1, 10]
    int timeout_ms = 10000;        // Clamped to [500, 60000]
};
constexpr BoundedRetryPolicy ResolveRetry(int req_attempts, int req_timeout_ms) noexcept {
    int a = req_attempts < 1 ? 1 : (req_attempts > 10 ? 10 : req_attempts);
    int t = req_timeout_ms < 500 ? 500 : (req_timeout_ms > 60000 ? 60000 : req_timeout_ms);
    return {a, t};
}
```

### `BP-03`: Graceful `SIGTERM` Stateful Handoff With `TimeoutStopSec` Headroom `[+]`
- **Evidence**: `INV-023/02` `P04` (`cloudflare/workerd @ 12d79f4`, `docs/systemd.md`).
- **Why Best Practice**:
  1. *Correctness*: On `SIGTERM`, stops accepting new connections, drains active requests, and completes stateful actor handoffs within `WORKERD_CLUSTER_STOP_TIMEOUT_MS` (`8s` default) after `WORKERD_SHUTDOWN_DELAY_MS`.
  2. *Security*: Prevents half-committed state writes or interrupted token revocations during rolling restarts.
  3. *Performance*: Enables zero-downtime deploys without dropping client connections.
  4. *Maintainability*: Explicit contract between runtime drain timers and orchestrator `TimeoutStopSec` / Kubernetes `terminationGracePeriodSeconds`.
  5. *Cost/Licensing*: Avoids costly incident rollbacks from mid-deploy `SIGKILL` storms.
- **Why Not Alternatives**: Setting `TimeoutStopSec` shorter than the cluster handoff window terminates nodes mid-transfer (see `AP-02`).

### `BP-04`: Privileged Socket Activation & Unprivileged Runtime Isolation `[+]`
- **Evidence**: `INV-023/02` `P05` (`cloudflare/workerd @ 12d79f4`, `docs/systemd.md`).
- **Why Best Practice**:
  1. *Correctness*: `systemd` binds privileged ports `80`/`443` and passes inherited descriptors (`--socket-fd http=3 --socket-fd https=4`) before worker execution begins.
  2. *Security*: Runs the edge/app runtime as `User=nobody`, `Group=nogroup` with `NoNewPrivileges=true` -- zero root workers and zero `CAP_NET_BIND_SERVICE` capability exposure.
  3. *Performance*: Negligible handoff cost; zero extra reverse-proxy hop strictly for port binding.
  4. *Maintainability*: Standard Linux hardening idiom across VMs, sovereign EU hosts, and bare-metal servers.
  5. *Cost/Licensing*: Shrinks blast radius if a runtime parser bug is exploited.
- **Why Not Alternatives**: Running application runtimes as root to bind port `443` hands attackers immediate host privilege escalation.

```ini
# Original illustrative systemd unit excerpt: socket activation + unprivileged worker
[Service]
User=nobody
Group=nogroup
NoNewPrivileges=true
ExecStart=/usr/local/bin/edge-runtime --socket-fd http=3 --socket-fd https=4
TimeoutStopSec=30s
```

### `BP-05`: Release-Enabled Native Runtime Hardening (`kj_enable_irequire`, Smart Pointers) `[+]`
- **Evidence**: `INV-023/02` `P06` (`cloudflare/workerd @ 12d79f4`, `docs/hardening.md`); Subject C [`c-cpp-and-rust-native.md`](../../c-cpp/core/c-cpp-native.md).
- **Why Best Practice**:
  1. *Correctness*: Keeping `kj_enable_irequire` active across *all* build types (including Release) turns silent UB/null-derefs into immediate controlled traps.
  2. *Security*: Prohibiting raw pointers/references in data fields and async/coroutine/lambda captures -- mandating `kj::Ptr`/`kj::Weak`/`kj::Rc`/`kj::WeakRc` -- shuts down use-after-free vectors in multi-tenant native hosts.
  3. *Performance*: Predictable cheap branch guards outweigh catastrophic security exposure.
  4. *Maintainability*: Mirrors Subject C Rust/C++ ownership rules directly inside C++ edge runtimes.
  5. *Cost/Licensing*: Prevents silent cross-tenant memory corruption bugs (`Apache-2.0`).
- **Why Not Alternatives**: Compiling assertions out of release builds converts recoverable defects into exploitable memory corruption.

### `BP-06`: Single-Threaded Co-Located Actor State (`SQLite`) & `compatibility_date` Pinning `[+]`
- **Evidence**: `INV-023/02` `P07`, `P08` (`cloudflare/workerd @ 12d79f4`, `README.md`, `actor-state.h`).
- **Why Best Practice**:
  1. *Correctness*: Serializing execution per named actor with co-located SQLite storage removes distributed lock contention for hot tenant/room keys; explicit `allowConcurrency` / `noCache` flags force deliberate opt-in for concurrent reads. Pinning `"compatibility_date"` (e.g., `"2026-10-01"`) keeps deployed behavior stable across runtime security upgrades.
  2. *Security*: Lets operators roll out runtime CVEs immediately without risking breaking changes in tenant code.
  3. *Performance*: Co-located reads/writes execute locally without cross-AZ network round-trips.
  4. *Maintainability*: Multi-year API evolution without flag-day migrations.
  5. *Cost/Licensing*: Reduces external database round-trip and lock-service bills.
- **Why Not Alternatives**: Unpinned rolling runtime upgrades break production tenants unpredictably during urgent security patches.

### `BP-07`: Egress-Aware Data Placement, Cell-Based Isolation & Split-Brain Prevention `[+]`
- **Evidence**: `INV-023/02` `P09`, `P10`, `P11` (architectural synthesis across AWS/Azure/GCP/R2/Hetzner).
- **Why Best Practice**:
  1. *Correctness*: Prevents partition split-brain by assigning **single-writer authority** (pinned home region / Durable Object routing) or quorum consensus (Raft/Paxos/Spanner) instead of uncoordinated dual writes.
  2. *Security*: **Cell-based architectures** partition tenants into independent cells (each surviving loss of one AZ), containing correlated failures or bad rollouts to `1/N` of users instead of 100% of a region.
  3. *Performance*: Deterministic routing keeps tenant requests inside their assigned cell; hot data stays co-located with compute.
  4. *Maintainability*: Testable DR runbooks with explicit RPO/RTO budgets per topology (`Multi-AZ` `RPO=0`, `Active-Passive` `RPO=sec--min`, `Air-Gapped Immutable Backup` for ransomware).
  5. *Cost/Licensing*: Placing read-heavy media/model weights in zero-/low-egress object stores (`R2`, `Tigris`, sovereign EU providers) stops hyperscaler egress fees from dominating TCO.
- **Why Not Alternatives**: Monolithic global clusters amplify single config pushes to total outages; naive cross-cloud replication explodes egress bills.

### `CP-01`: Multi-Cloud Portability Boundaries vs Hyperscaler Depth `[ ]`
- **Evidence**: `INV-023/02` `P12` (AWS/Azure/GCP vs Cloudflare/Fly/Hetzner/OVHcloud/Scaleway/Equinix Metal).
- **Apply Only When**: Standardize portable seams at **data formats, OCI/Wasm artifacts, OpenTelemetry, and S3-compatible APIs** when EU sovereignty, exit leverage, or egress economics matter.
- **Do NOT Apply When**: Rebuilding managed databases/IAM/queues manually across clouds just to chase theoretical zero-lock-in purity.
- **Why Conditional (5-Pillar Trade-Off)**: Pure lowest-common-denominator portability sacrifices deep managed primitives (`Spanner`, `Entra ID`, `DynamoDB`, `Durable Objects`) and inflates undifferentiated ops overhead.

### `CP-02`: Local/On-Prem CPU/NPU/GPU vs Specialized Cloud GPU/AI Hosting `[ ]`
- **Evidence**: `INV-023/02` `P13`; Subject D [`cross-stack-and-local-cpu-npu-gpu-hosting.md`](../../ai-ml/pipelines-protocols-hosting/cross-stack-and-local-cpu-npu-gpu-hosting.md), [`ai-ml-dl-genai-and-mlops-pipelines.md`](../../ai-ml/pipelines-protocols-hosting/ai-ml-dl-genai-and-mlops-pipelines.md).
- **Apply Only When**: Use specialized GPU clouds (`CoreWeave`, `Modal`, `Lambda`) for bursty training, fine-tuning, and elastic large-model inference; use local/on-prem CPU/NPU/GPU hosting for air-gapped privacy, deterministic latency, and zero per-token egress.
- **Do NOT Apply When**: Locking model weights into proprietary cloud-only formats instead of portable `ONNX`/`GGUF`/`safetensors`.
- **Why Conditional (5-Pillar Trade-Off)**: Trades capital/ops burden and hardware ceilings against per-token cloud cost, egress, and data-residency compliance.

---

## 4. Non-Best-Practices & Anti-Patterns ([-])

### `AP-01`: Naive Cross-Cloud Active-Active Writes Without Consensus `[-]`
- **Evidence**: `INV-023/02` `P11`, `P14`.
- **What It Looks Like**: Pointing DNS failover/geo-routing at two independently writable databases across regions or clouds using asynchronous replication only.
- **Why It Is a Bad Practice**: Network partitions produce silent **split-brain writes** and unrecoverable data divergence when links recover.
- **Replace With**: Use single-writer home-region authority, per-tenant cell pinning, or quorum consensus (`Raft`/`Paxos`/`Spanner`, `BP-07`).

### `AP-02`: Unbounded Retry Storms & Missing `TimeoutStopSec` Drain Headroom `[-]`
- **Evidence**: `INV-023/02` `P03`, `P04`, `P14` (`cloudflare/workerd @ 12d79f4`).
- **What It Looks Like**: Retrying failed actor/RPC calls indefinitely without deadlines, or configuring `systemd` `TimeoutStopSec` / K8s grace periods shorter than `WORKERD_CLUSTER_STOP_TIMEOUT_MS`.
- **Why It Is a Bad Practice**: Retries amplify transient failures into total outage; premature `SIGKILL` aborts stateful handoffs mid-flight.
- **Replace With**: Enforce clamped `BoundedRetryPolicy` (`BP-02`) and set `TimeoutStopSec > shutdown_delay + cluster_stop_timeout` (`BP-03`).

### `AP-03`: Baking Ephemeral Keys, Sockets, or Tenant Secrets Into Snapshots `[-]`
- **Evidence**: `INV-023/02` `P02`, `P14` (`cloudflare/workerd @ 12d79f4`, `docs/startup-snapshot.md`).
- **What It Looks Like**: Capturing live `cryptoKey` handles, socket connections, `memoryCache` entries, or tenant credentials inside reusable VM or V8 zygote startup snapshots.
- **Why It Is a Bad Practice**: Leaks secrets across tenants/isolates/PoPs and crashes restored workers with stale host-bound descriptors.
- **Replace With**: Reject stateful/host-bound bindings fail-closed during snapshot validation (`BP-01`) and inject scoped credentials at runtime only.

---

## 5. Production Hardening & Review Checklist

- [ ] Stateless startup snapshots explicitly reject `cryptoKey`, caches, sockets, and tenant-bound handles (`BP-01`, `AP-03`).
- [ ] All RPC/actor clients enforce a single clamped retry count and deadline budget (`BP-02`, `AP-02`).
- [ ] Orchestrator `TimeoutStopSec` / grace period strictly exceeds `shutdown_delay + cluster_handoff_timeout` (`BP-03`, `AP-02`).
- [ ] Custom edge/VM services bind privileged ports via socket activation and run unprivileged with `NoNewPrivileges=true` (`BP-04`).
- [ ] Native multi-tenant host runtimes keep bounds/null checks enabled in Release and forbid raw pointers in async captures (`BP-05`).
- [ ] Hosted runtime configs pin explicit `compatibility_date` and serialize hot actor state with explicit concurrency flags (`BP-06`).
- [ ] Data placement models egress cost explicitly; HA topologies assign cells + single-writer/quorum authority with tested DR failovers (`BP-07`, `AP-01`).
- [ ] Portability boundaries standardize on OCI/Wasm/OTel/S3 and `ONNX`/`GGUF`/`safetensors` rather than bespoke multi-cloud abstractions (`CP-01`, `CP-02`).

---

## 6. Source Citations

- [`../methodology.md`](../../methodology.md) -- Stage 3 5-Pillar Justification Rubric, classification criteria, and layout.
- `INV-023/02` (`02-multi-cloud-niche-providers-and-ha.md`) -- Attributed patterns `P01`--`P14` (`cloudflare/workerd @ 12d79f4` + hyperscaler/niche synthesis).
- [`../multi-language-engineering/c-cpp-and-rust-native.md`](../../c-cpp/core/c-cpp-native.md) -- Subject C native memory safety and ownership invariants.
- [`../ai-ml-and-local-hosting/cross-stack-and-local-cpu-npu-gpu-hosting.md`](../../ai-ml/pipelines-protocols-hosting/cross-stack-and-local-cpu-npu-gpu-hosting.md) & [`../ai-ml-and-local-hosting/ai-ml-dl-genai-and-mlops-pipelines.md`](../../ai-ml/pipelines-protocols-hosting/ai-ml-dl-genai-and-mlops-pipelines.md) -- Subject D local vs cloud AI hosting.
