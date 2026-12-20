# IaC, State/Snapshots, Secrets Management & Zero-Trust Identity

| Field | Value |
| --- | --- |
| **Domain** | `cloud-and-iac` (Subject F, `INV-023` Doc 1/3) |
| **Target Scope** | Multi-cloud/native IaC (`OpenTofu`, `Pulumi`, `Azure Bicep`, `AWS CDK`, `Terraform`/`Ansible` trade-offs), state encryption/locking/snapshots, dynamic secrets (`OpenBao`, `ESO`), and Zero-Trust workload identity (`OIDC`, `SPIFFE/SPIRE`) |
| **Side** | Cloud Infrastructure / Platform Engineering / CI/CD / Security |
| **Stage 4 Skills** | Deferred (knowledge & examples only per multi-subject policy) |
| **Justification Rubric** | [methodology.md](../../methodology.md) (5-Pillar Rubric) |
| **Primary Evidence** | `INV-023/01` (`P01`--`P14`) |
| **Upstream Subjects** | [python-engineering.md](../../python/core/python-engineering.md) (`SecretStr`, typed config), [ai-ml-dl-genai-and-mlops-pipelines.md](../../ai-ml/pipelines-protocols-hosting/ai-ml-dl-genai-and-mlops-pipelines.md) (dual-plane `AuthPolicy`) |

---

## 1. Context & When to Apply

Use this guide when architecting Infrastructure-as-Code (IaC) pipelines, securing remote state files and plan artifacts, deploying dynamic secrets engines, syncing secrets into Kubernetes, or eliminating static CI/CD credentials. It distills **`INV-023` Slice 1 (`P01`--`P14`)**, linking **Subject C** typed config/linter discipline and **Subject D** dual-plane AI `AuthPolicy`.

**Scope & license hygiene**: Stage 4 skills for Subject F are **deferred**. All snippets below are minimal, original, license-clean illustrations; upstream SHAs are recorded in `INV-023/01`.

---

## 2. Decision & Justification Matrix (`[+]` vs. `[ ]` vs. `[-]`)

| ID | Status | Pattern / Decision | Primary Evidence | 5-Pillar Summary (Correctness / Sec / Perf / Maint / Ops) |
| --- | --- | --- | --- | --- |
| `BP-01` | `[+]` | `OpenTofu` client-side `AES-GCM` state/plan encryption + `serial`/`lineage` check | `P01` (`opentofu/state.go`) | Protects remote state/plan backups at rest; stops cross-stack state mix-ups |
| `BP-02` | `[+]` | Stateless cloud-native control planes (`Bicep` / `AWS CDK`) for single-cloud | `P03` (`Azure/bicep`, `aws-cdk`) | Zero separate `.tfstate` blob to lock, encrypt, corrupt, or lose |
| `BP-03` | `[+]` | Compile-time IaC security linting (`@secure()` taint flow, no literal admins) | `P04` (`Azure/bicep` analyzer) | Catches secret leaks in ARM history and default usernames before deploy |
| `BP-04` | `[+]` | Late-bound secret dynamic references (`CfnDynamicReference` / Key Vault ref) | `P05` (`cfn-dynamic-reference.ts`) | Keeps templates, plans, and state files free of plaintext secret values |
| `BP-05` | `[+]` | `OpenBao` dynamic short-lived secrets w/ mandatory leases, renewal & revocation | `P06` (`openbao/lease.mdx`) | Replaces static passwords with `15m--24h` auto-revoked credentials |
| `BP-06` | `[+]` | `ESO` `ExternalSecret` explicit `CreationPolicy`/`DeletionPolicy`/`NullBytePolicy` | `P07` (`externalsecret_types.go`) | Safe GC ownership, prevents surprise outages, rejects `NUL`-truncated secrets |
| `BP-07` | `[+]` | Zero-Trust workload identity (`OIDC` federation w/ pinned `sub` + `SPIFFE/SPIRE`) | `P08` (NIST SP 800-207) | Eliminates static cloud keys via `15--60m` STS tokens & short-lived mTLS SVIDs |
| `BP-08` | `[+]` | Remote state locking, immutable WORM snapshots & alert-only drift detection | `P09`, `P10` (`MPL-2.0` vs `BSL-1.1`) | Blocks concurrent state overwrites; prefers OSI `MPL-2.0` forks for hosted SaaS |
| `CP-01` | `[ ]` | `OpenTofu` state encryption threat-model non-goals (replay, stdout, operator) | `P02` (`state_encryption.md`) | Encryption alone does NOT stop rollback/replay or CLI JSON leaks -- add WORM |
| `CP-02` | `[ ]` | `ClusterSecretStore` namespace scoping & `Terraform`/`Ansible` brownfield estates | `P10`, `P13`, Section 2 | Scope `ClusterSecretStore` strictly; weigh `BSL-1.1`/`GPL-3.0` before embedding |
| `CP-03` | `[ ]` | `Pulumi` general-purpose SDKs (`C#`/`F#`/`TS`/`Py`) vs declarative HCL/DSL | Section 2 | Great for shared types/tests; watch imperative loops causing unintended churn |
| `AP-01` | `[-]` | Plaintext secrets in `.tfstate`, `.env`, plan artifacts, stdout JSON, or Git | `P02`, `P11` | Exposes full estate credentials on bucket misconfig, CI log leak, or commit |
| `AP-02` | `[-]` | Long-lived static CI/CD cloud access keys & wildcard IAM (`*:*`) | `P12`, Subject D `AuthPolicy` | Permanent blast radius on token leak; violates least privilege & NIST SP 800-207 |
| `AP-03` | `[-]` | Unbounded `ClusterSecretStore` & blind auto-apply on production drift | `P09`, `P13` | Lets compromised dev namespaces read prod secrets or revert emergency fixes |

---

## 3. Recommended Best Practices (`[+]`) & Conditional Patterns (`[ ]`)

### `[+]` BP-01: `OpenTofu` Client-Side `AES-GCM` State/Plan Encryption (`P01`)

- **Why Best Practice**: Enable client-side `AES-GCM` envelope encryption (KMS, `OpenBao`, or PBKDF2 key providers with `old -> new` rotation fallback) for **both** remote state and binary plan files. Verify that unencrypted passthrough **`serial` and `lineage`** metadata match the decrypted payload inside (`opentofu/internal/encryption/state.go`) so two stacks can never be cross-wired silently.
- **Why Not Alternatives**: Server-side bucket encryption alone leaves state readable to anyone holding storage-read IAM permissions.

### `[+]` BP-02: Stateless Cloud-Native Control Planes (`Bicep` / `AWS CDK`) (`P03`)

- **Why Best Practice**: On single-cloud estates, prefer **Azure Bicep -> ARM** or **AWS CDK -> CloudFormation**, where the cloud control plane *is* the authoritative state store -- removing separate `.tfstate` locking, backup, corruption, and encryption chores. Reserve `OpenTofu` or `Pulumi` for multi-cloud, Kubernetes, DNS, or SaaS provider graphs.

### `[+]` BP-03: Compile-Time IaC Security Linting (`Bicep` Analyzer Rules) (`P04`)

- **Why Best Practice**: Enable semantic-model security linters as **`error`** gates in CI (mirroring **Subject C** compiler/linter hygiene). Specifically enforce taint tracking of `@secure()` parameters into unannotated module inputs (`no-secure-values-in-insecure-inputs`, stopping plaintext leaks into ARM deployment history) and AST checks banning hardcoded admin usernames (`adminusername-should-not-be-literal`), alongside `checkov`/`trivy config`.

### `[+]` BP-04: Late-Bound Dynamic Secret References (`P05`)

- **Why Best Practice**: Never fetch plaintext secret values during `synth`/`plan`. Emit opaque deploy-time references (`{{resolve:secretsmanager:<arn>}}` via `CfnDynamicReference` or `@Microsoft.KeyVault(SecretUri=...)`) so IaC templates, plans, and state files contain **zero** secret material.

```yaml
# Original minimal late-bound secret reference (resolved at deploy/runtime only)
env:
  DB_PASSWORD_REF: "{{resolve:secretsmanager:prod/orders/db:SecretString:password}}"
  # Never interpolate resolved secret plaintext into templates, plans, or outputs.
```

### `[+]` BP-05: `OpenBao` Dynamic Secrets w/ Mandatory Leases (`P06`)

- **Why Best Practice**: Issue ephemeral DB credentials, K8s service-account tokens, cloud STS creds, and TLS certs through **`OpenBao`** (`MPL-2.0`) with mandatory **`lease_id` + TTL (`15 min`--`24 h`)**. Consumers renew while active; expiry or parent-token revocation automatically deletes the underlying credential, slashing compromise dwell time.

### `[+]` BP-06: `ESO` `ExternalSecret` Lifecycle Controls (`P07`)

- **Why Best Practice**: When bridging vaults into Kubernetes with **External Secrets Operator (`Apache-2.0`)**, declare all three policies explicitly: **`CreationPolicy`** (safe ownership/collision rules), **`DeletionPolicy`** (`Retain`/`Merge` to prevent accidental upstream deletes from wiping live pods), and **`NullBytePolicy: Fail`** (rejecting unexpected `\0` bytes that truncate C/env-var consumers). Pair with short `refreshInterval` and etcd encryption-at-rest (or Secrets Store CSI Driver to skip etcd entirely).

### `[+]` BP-07: Zero-Trust Workload Identity (`OIDC` + `SPIFFE/SPIRE`) (`P08`)

- **Why Best Practice**: Eliminate static API keys across CI/CD and service meshes:
  - **CI/CD -> Cloud**: Exchange signed OIDC JWTs for `15--60 min` STS/IAM tokens, pinning exact **`sub` claims** (`repo:org/app:environment:prod`, never `repo:org/*`).
  - **Service-to-Service**: Issue short-lived `X.509` SVIDs via **`SPIFFE/SPIRE`** for mutual TLS (`mTLS`) and attribute-based authorization. Pair with **Subject D** dual-plane `SystemAuthPolicy`/`UserAuthPolicy` OBO scoping on AI/RAG services.

### `[+]` BP-08: State Locking, WORM Snapshots, Alert-Only Drift & `MPL-2.0` (`P09`, `P10`)

- **Why Best Practice**: Always enable remote state locking (`S3` lockfile/DynamoDB, `GCS` generation lock, `AzBlob` lease) with **versioned immutable snapshots** (WORM/retention), run `plan`/`what-if` on every PR, and schedule **alert-only** drift checks. For new platforms or embedded commercial SaaS offerings, favor **`MPL-2.0` OSI forks (`OpenTofu`, `OpenBao`)** over `BSL-1.1`-licensed `Terraform`/`Vault` to eliminate commercial-hosting ambiguity.

### `[ ]` CP-01: State Encryption Threat-Model Non-Goals (`P02`)

- **Apply Only When**: Designing threat models around `OpenTofu` client-side encryption.
- **Remember**: Encryption does **NOT** defend against (1) secrets printed to CLI JSON/stdout outputs, (2) **state replay/rollback attacks** swapping current state with an older valid snapshot, or (3) a malicious operator holding the decryption key. Pair encryption with WORM versioning, masked CI logs, and zero-secret outputs.

### `[ ]` CP-02: `ClusterSecretStore` Scoping & Brownfield Estates (`P10`, `P13`)

- **Apply Only When**: Using `ESO` `ClusterSecretStore` across multi-tenant clusters (ALWAYS constrain with explicit `namespaces`/`matchLabels` selectors), or maintaining existing `Terraform` (`BSL-1.1`) / `Ansible` (`GPL-3.0`) estates while scheduling OSI evaluation.

### `[ ]` CP-03: `Pulumi` General-Purpose SDKs (`INV-023/01` Section 2)

- **Apply Only When**: App teams benefit from shared `C#`/`F#`/`TS`/`Python` types, unit tests, and Automation API. Guard imperative loops against unintended resource churn and mark secret outputs explicitly (`--secret`).

---

## 4. Non-Best-Practices & Anti-Patterns (`[-]`)

### `[-]` AP-01: Plaintext Secrets in State, Plans, Env Files, Logs, or Git (`P02`, `P11`)

- **What It Looks Like**: Committing `.tfstate`/`.env`/unencrypted plan files, printing secrets in `output` blocks, or baking secret strings into synthesized templates.
- **Why It Is a Bad Practice**: One misconfigured bucket, leaked CI artifact, or git push compromises the entire environment.
- **Replace With**: Client-side state/plan encryption (`BP-01`), late-bound dynamic refs (`BP-04`), dynamic leases (`BP-05`), and pre-commit secret scanning (`Subject C` `SecretStr`).

### `[-]` AP-02: Static Long-Lived IAM Keys & `*:*` Wildcards (`P12`)

- **What It Looks Like**: Storing `AWS_SECRET_ACCESS_KEY` or service-account JSON keys in CI secrets, or granting wildcard `Action: "*"` / `Resource: "*"` policies.
- **Why It Is a Bad Practice**: Static keys never expire automatically and widen compromise blast radius across all accounts/services.
- **Replace With**: Pinned-`sub` OIDC federation (`BP-07`) and least-privilege resource-scoped IAM roles.

### `[-]` AP-03: Unbounded `ClusterSecretStore` & Blind Drift Auto-Apply (`P09`, `P13`)

- **What It Looks Like**: Allowing every namespace to query a prod `ClusterSecretStore`, or automatically running `apply` on scheduled drift checks in production.
- **Why It Is a Bad Practice**: Lets a compromised dev pod exfiltrate prod secrets and lets drift jobs accidentally overwrite active incident mitigations.
- **Replace With**: Namespace-scoped `ClusterSecretStore` selectors (`CP-02`) and **alert-only** drift jobs requiring reviewed PR/change tickets (`BP-08`).

---

## 5. Production Hardening & Review Checklist

- [ ] State-file IaC enables client-side `AES-GCM` encryption + `serial`/`lineage` validation + WORM versioning + remote locking (`BP-01`, `BP-08`, `CP-01`).
- [ ] Single-cloud estates evaluate stateless `Bicep`/`CDK` first; CI runs semantic security linters as errors (`BP-02`, `BP-03`).
- [ ] All IaC templates pass opaque secret *references*, never plaintext values or secret outputs (`BP-04`, `AP-01`).
- [ ] Dynamic credentials use `OpenBao` TTL leases (`15m--24h`) with auto-revocation (`BP-05`).
- [ ] `ESO` manifests set `CreationPolicy`, `DeletionPolicy`, `NullBytePolicy: Fail`, and namespace-scoped `ClusterSecretStore` (`BP-06`, `CP-02`, `AP-03`).
- [ ] CI/CD uses pinned-`sub` OIDC federation; services use `SPIFFE/SPIRE` mTLS; zero static keys or `*:*` IAM (`BP-07`, `AP-02`).
- [ ] Drift detection is alert-only; license review confirms `MPL-2.0` vs `BSL-1.1`/`GPL-3.0` (`BP-08`, `AP-03`).

---

## 6. Source Citations

- Justification rubric: [methodology.md](../../methodology.md)
- Primary static research (`P01`--`P14`): `INV-023/01`
- Upstream Subjects C & D:
  - [python-engineering.md](../../python/core/python-engineering.md)
  - [ai-ml-dl-genai-and-mlops-pipelines.md](../../ai-ml/pipelines-protocols-hosting/ai-ml-dl-genai-and-mlops-pipelines.md)
- Upstream provenance: `opentofu @ 1e91994` MPL-2.0, `pulumi @ a430c03` Apache-2.0, `Azure/bicep @ 504631c` MIT, `aws/aws-cdk @ c6986a8` Apache-2.0, `openbao @ 212185b` MPL-2.0, `external-secrets @ 3384e87` Apache-2.0
