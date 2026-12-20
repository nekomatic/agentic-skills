# Local/On-Prem Testing & Cloud Emulators

- **Domain**: `cloud-and-iac` (Subject F -- Cloud Services, IaC, Zero-Trust & Local Testing; Stage 3, Doc 3/3)
- **Stage 4 Skills**: **Deferred** (knowledge + examples only)
- **Target Scope**: Local/on-prem cloud emulators, CI/CD test harnesses, and ephemeral cloud sandboxes (`.NET <= 10`, Python, and container/CLI tooling)
- **Side**: Testing / CI-CD / Local Tooling / Shared
- **Justification Rubric**: [`../methodology.md`](../../methodology.md)
- **Primary Evidence**: `INV-023/03` (`P01`--`P14`; `localstack/localstack @ 8b9a79f`, `openbao/openbao @ 212185b`)
- **Cross-Subject Links**:
  - Subject C: [`python-engineering.md`](../../python/core/python-engineering.md), [`c-cpp-and-rust-native.md`](../../c-cpp/core/c-cpp-native.md)
  - `INV-016`: [`rules-hooks-plugins-and-sandboxing.md`](../../agentic/harness-and-plugins/rules-hooks-plugins-and-sandboxing.md), [`iterative-loops-automation-and-agent-evals.md`](../../agentic/loops-and-evals/iterative-loops-automation-and-agent-evals.md)

## 1. Context & When to Apply

Cloud-backed applications need fast, deterministic inner-loop tests that run locally and in pull-request CI without billing risk or live production exposure. However, local emulators diverge from real cloud control planes on IAM condition keys, KMS grants, VPC/PrivateLink networking, eventual consistency, and throttling quotas.

This document codifies when to rely on local emulators (`LocalStack`, `Azurite`, GCP emulators, `OpenBao` dev mode, `Kind`/`k3d`), how to harden them against credential leaks and cross-environment misrouting, and when to escalate verification to TTL-reaped real cloud sandboxes.

### Key Version & Licensing Caveats

- **LocalStack (`localstack/localstack @ 8b9a79f`)**: Core framework is **Apache-2.0** (`LICENSE.txt`), while commercial Pro offerings and images are governed by a separate **commercial Pro EULA** (`docs/end_user_license_agreement/README.md`). Never assume Pro-only features (such as extended IAM enforcement) are Apache-2.0.
- **OpenBao (`openbao/openbao @ 212185b`)**: **MPL-2.0**. `dev` mode runs an unpersisted, loopback-only real policy engine; never use it outside ephemeral dev/test.
- **Other Synthesized Emulators**: **Azurite** (MIT), **GCP Emulators** (Apache-2.0 / Google Cloud CLI), and **Kind/k3d/Testcontainers** (Apache-2.0 / MIT).
- **`.NET <= 10` Cap**: Any `.NET` test harness references target `.NET 8/9/10` only.

## 2. Decision & Justification Matrix ([+] vs. [ ] vs. [-])

| ID | Status | Title | Evidence | 5-Pillar Rationale Summary |
|---|---|---|---|---|
| `BP-01` | `[+]` | Snapshot-Based Cloud Parity Testing (`snapshot.json`) | `P01` | Detects response-shape and error-code drift objectively by replaying recorded real-cloud snapshots against emulators. |
| `BP-02` | `[+]` | Cross-Account IAM `role_arn` Test Fixtures | `P02` | Catches ambient-permission assumptions early by requiring explicit source-account IAM roles in multi-account tests. |
| `BP-03` | `[+]` | Typed `ServiceProvider` Plugin & Lifecycle Hooks | `P03` | Isolates emulator service setup/teardown inside explicit `on_after_init`/`on_before_start`/`on_before_stop` phases. |
| `BP-04` | `[+]` | Explicit OSS Core vs. Commercial EULA Separation | `P04` | Prevents unexpected licensing or auth-token CI breakage by pinning edition boundaries explicitly. |
| `BP-05` | `[+]` | Loopback `127.0.0.1`, Ephemeral Ports & Synthetic Creds | `P06`, `P07` | Eliminates LAN exposure, parallel CI port collisions, and accidental production key usage. |
| `BP-06` | `[+]` | Deterministic IaC/Snapshot Seeding & WSL Docker `--rm` | `P08`, `P09` | Guarantees repeatable state and clean teardown without mounting host credential directories (`~/.aws`, `~/.azure`, `~/.ssh`). |
| `BP-07` | `[+]` | Two-Tier Testing Pyramid & Fail-Closed Harness Config | `P10`, `P14` | Balances fast PR feedback (~90% emulator) with real-cloud parity (~10% TTL-reaped sandbox) under strict config validation. |
| `CP-01` | `[ ]` | Deterministic Test Classification (Unit/Integration/Acceptance) | `P05` | Valid when test suites separate inner-loop mocks, parity-validated emulator tests, and real-cloud release gates. |
| `CP-02` | `[ ]` | Commercial Pro Extended IAM Emulation vs. Real Sandboxes | `P04`, `P10`, `P11` | Justified only when commercial licensing is approved and team still keeps a real-cloud pre-prod contract tier. |
| `CP-03` | `[ ]` | `OpenBao` `dev` Mode & `Kind`/`k3d` Control-Plane Suites | `INV-023/03` Section 2 | Valid for ephemeral CI policy/RBAC/mTLS contract tests; never valid for persistence, cloud LB, or CNI parity. |
| `AP-01` | `[-]` | Assuming Emulator Green Build == Real-Cloud Parity | `P11` | Misses IAM conditions, KMS grants, PrivateLink, eventual consistency, and `429`/`SlowDown` throttling. |
| `AP-02` | `[-]` | Reusing Production Secrets or `0.0.0.0` Binding | `P12` | Exposes unauthenticated emulator endpoints on shared networks or risks destructive mutations against live accounts. |
| `AP-03` | `[-]` | Unguarded Hardcoded `endpoint_url` Overrides | `P13` | Silently misroutes traffic between local emulators and live cloud endpoints when environment guards are absent. |
| `AP-04` | `[-]` | Host Credential Mounts & Missing Container Cleanup | `P09`, `P12` | Leaks developer/CI credentials into containers and leaves stale state/ports across runs. |

## 3. Recommended Best Practices ([+]) & Conditional Patterns ([ ])

### `BP-01` `[+]`: Snapshot-Based Cloud Parity Testing (`snapshot.json`)

- **Why Best Practice**: Recording real-cloud integration responses into versioned `snapshot.json` fixtures and replaying them against local emulators (`localstack/localstack @ 8b9a79f`, `docs/testing/parity-testing/README.md`) grounds mock behavior in reality. Across all 5 pillars: improves correctness (catches payload/error drift), security (reveals auth error mismatches), memory/perf (no live cloud calls on every PR), maintainability (diffable JSON contracts), and ops hygiene (objective parity tracking).
- **Why Not Alternatives**: Hand-authored mock responses silently rot as cloud APIs evolve and falsely report green builds when error envelopes diverge.

### `BP-02` `[+]`: Multi-Account / Multi-Region Cross-Account IAM `role_arn` Fixtures

- **Why Best Practice**: Requiring tests to configure explicit source-account IAM roles (`role_arn`) for cross-account inter-service calls (`docs/testing/multi-account-region-testing/README.md`) prevents tests from passing solely due to flat, overly permissive ambient emulator identities. Improves correctness, security (least privilege), maintainability, and real-cloud portability.
- **Why Not Alternatives**: Single-account flat admin fixtures hide missing trust policies, region mismatches, and cross-account KMS/bucket policy denials until production deployment.

### `BP-03` `[+]`: Typed `ServiceProvider` Plugin & `ServiceLifecycleHook` Architecture

- **Why Best Practice**: Modeling emulator extensions and custom test doubles with a typed provider protocol and explicit lifecycle hooks (`on_after_init`, `on_before_start`, `on_before_stop`; `localstack-core/localstack/services/plugins.py`) keeps startup ordering deterministic and teardown leak-free under concurrent test suites.
- **Why Not Alternatives**: Ad-hoc global module imports and implicit side effects cause flaky startup races and leaked sockets across parallel runners.

```python
from typing import Protocol


class ServiceLifecycleHook(Protocol):
    """Minimal contract for deterministic emulator fixture phases."""

    def on_after_init(self) -> None: ...
    def on_before_start(self) -> None: ...
    def on_before_stop(self) -> None: ...
```

### `BP-04` `[+]`: Clear OSS Core vs. Commercial EULA Separation

- **Why Best Practice**: Explicitly documenting whether a CI pipeline targets Apache-2.0 core (`LocalStack` OSS) or a separately licensed commercial Pro image (`docs/end_user_license_agreement/README.md`) prevents license compliance surprises, unauthenticated image-pull failures, and accidental dependency on gated features (Pillar 5: operational and licensing hygiene).
- **Why Not Alternatives**: Treating OSS and commercial Pro images as interchangeable causes abrupt CI breakage when tokens expire or license audits flag unapproved commercial usage.

### `BP-05` `[+]`: Loopback-Only Binding (`127.0.0.1`), Ephemeral Ports & Synthetic Dummy Credentials

- **Why Best Practice**: Binding emulators exclusively to `127.0.0.1` with dynamically assigned host ports and synthetic dummy credentials (`AWS_ACCESS_KEY_ID=test`, `000000000000`, Azurite dev key, OpenBao ephemeral dev token) eliminates LAN exposure, CI port collisions, and accidental live-account authentication. Aligns with `INV-016` sandboxing (`rules-hooks-plugins-and-sandboxing.md`).
- **Why Not Alternatives**: Fixed shared ports break parallel builds; `0.0.0.0` exposes unauthenticated endpoints to adjacent hosts; real keys in local test shells invite destructive leaks.

### `BP-06` `[+]`: Deterministic IaC/Snapshot Seeding & WSL Docker `--rm` Isolation

- **Why Best Practice**: Seeding buckets, queues, and schemas via idempotent IaC (`OpenTofu`/`Bicep`/`Pulumi`) or snapshot restore before each suite ensures repeatability across runs. Launching emulators via `wsl docker run --rm` (or Testcontainers with automatic reaper cleanup) and explicitly forbidding host credential directory mounts (`~/.aws`, `~/.azure`, `~/.ssh`) satisfies security, cleanup, and portability pillars.
- **Why Not Alternatives**: Reusing long-lived local containers accumulates hidden drift between test runs; mounting `~/.aws` exposes ambient prod profiles to untrusted test code.

```powershell
# Original illustrative WSL Docker launch: loopback only, ephemeral host port,
# synthetic dummy credentials, --rm cleanup, zero host credential mounts.
wsl docker run --rm -d `
  -p 127.0.0.1::4566 `
  -e AWS_ACCESS_KEY_ID=test `
  -e AWS_SECRET_ACCESS_KEY=test `
  -e AWS_DEFAULT_REGION=us-east-1 `
  localstack/localstack:latest
```

### `BP-07` `[+]`: Two-Tier Testing Pyramid & Strict Fail-Closed Harness Config Validation

- **Why Best Practice**: Run ~90% of PR unit and component tests against fast local emulators (`LocalStack`, `Azurite`, `Kind`, `OpenBao`) and reserve ~10% of pre-merge/nightly contract tests for TTL-reaped real cloud sandboxes. Validate test harness configuration strictly (Subject C `python-engineering.md`: `extra="forbid"`, `SecretStr`, explicit loopback check; `INV-016`: `network_access = false` default inside agentic sandboxes) so missing isolation markers fail closed rather than falling back to live cloud endpoints.
- **Why Not Alternatives**: 100% live-cloud testing destroys inner-loop speed and blows FinOps budgets; 100% emulator testing ships parity bugs to production.

```python
from ipaddress import ip_address
from urllib.parse import urlparse

from pydantic import BaseModel, ConfigDict, SecretStr, model_validator


class EmulatorConfig(BaseModel):
    model_config = ConfigDict(extra="forbid", frozen=True)

    env_mode: str
    endpoint_url: str
    access_key: SecretStr
    secret_key: SecretStr

    @model_validator(mode="after")
    def require_isolated_loopback(self) -> "EmulatorConfig":
        if self.env_mode != "local-test":
            raise ValueError("Emulator endpoint allowed only when env_mode='local-test'")
        host = urlparse(self.endpoint_url).hostname
        if host is None or (host != "localhost" and not ip_address(host).is_loopback):
            raise ValueError(f"Non-loopback emulator host rejected: {host!r}")
        return self
```

### `CP-01` `[ ]`: Deterministic Test Classification (Unit vs. Parity-Validated Integration vs. Acceptance)

- **Apply Only When**: Your CI pipeline enforces distinct stages for fast unit tests, emulator-backed integration tests, and acceptance/contract tests targeting real cloud sandboxes (`docs/testing/test-types/README.md`).
- **Do NOT Apply When**: All tests share a single flat tag and gate releases without distinguishing emulator results from real-cloud verification.
- **Why Conditional**: Requires explicit pipeline discipline and metadata tagging, which pays off as team and service count scale.

### `CP-02` `[ ]`: Commercial Pro Extended IAM Emulation vs. Ephemeral Real-Cloud Sandboxes

- **Apply Only When**: Organization holds an approved commercial Pro license, requires tighter local IAM/event-bridge fidelity inside PR loops, **and** still runs a TTL-reaped real-cloud pre-prod tier.
- **Do NOT Apply When**: License approval is absent or the team intends to eliminate real-cloud testing entirely.
- **Why Conditional**: Higher local fidelity reduces feedback latency, but creates commercial vendor/token coupling and still cannot replace real AWS/Azure/GCP control planes (`P04`, `P11`).

### `CP-03` `[ ]`: `OpenBao` `dev` Mode & `Kind`/`k3d` Control-Plane Suites

- **Apply Only When**: Running ephemeral CI contract tests for secrets/mTLS policies (`OpenBao` real engine, zero persistence) or Kubernetes RBAC/Admission/Operator/Helm/NetworkPolicy (`Kind`/`k3d` real API server and etcd reconciliation).
- **Do NOT Apply When**: Validating cloud-specific load balancers, CNI plugins, persistent storage durability, or multi-region replication lag.
- **Why Conditional**: Both run authentic control-plane engines locally, giving much higher fidelity than REST mocks, while still lacking cloud networking and persistence guarantees.

## 4. Non-Best-Practices & Anti-Patterns ([-])

### `AP-01` `[-]`: Assuming Emulator Green Build Equals IAM / VPC / Quota Parity

- **What It Looks Like**: Shipping directly to production after local emulator suites pass, with zero real-cloud staging or ephemeral sandbox verification.
- **Why It Is a Bad Practice**: `INV-023/03` (Section 2, `P11`) documents that local emulators routinely miss IAM condition keys, KMS grants, PrivateLink routing, NACLs, eventual consistency lag, Spanner TrueTime semantics, and throttling errors (`429`/`SlowDown`).
- **Replace With**: Two-tier testing pyramid (`BP-07`) backed by `snapshot.json` parity checks (`BP-01`) and TTL-reaped real-cloud contract verification.

### `AP-02` `[-]`: Reusing Production Secrets or Exposing `0.0.0.0` Emulators

- **What It Looks Like**: Passing live cloud access keys into local emulator shells or binding `OpenBao`/`LocalStack`/`Azurite` to `0.0.0.0` on developer laptops or shared CI workers.
- **Why It Is a Bad Practice**: `INV-023/03` (`P12`) highlights both credential leakage and destructive mutation risks when unauthenticated dev endpoints are reachable or live credentials fall through on misconfigured tests.
- **Replace With**: Loopback-only `127.0.0.1`, ephemeral ports, and strictly synthetic dummy credentials (`BP-05`).

### `AP-03` `[-]`: Unguarded Hardcoded `endpoint_url` Overrides

- **What It Looks Like**: Setting custom `endpoint_url` overrides globally via hardcoded defaults or unchecked env vars without an explicit isolation guard.
- **Why It Is a Bad Practice**: `INV-023/03` (`P13`) notes that absent fail-closed guards allow traffic to silently misroute between local emulators and live environments depending on which env var is set or omitted.
- **Replace With**: Strict fail-closed configuration validation (`BP-07`: `extra="forbid"`, `SecretStr`, explicit `env_mode` and loopback check).

### `AP-04` `[-]`: Mounting Host Credential Directories or Omitting `--rm` Cleanup

- **What It Looks Like**: Running emulator containers with `-v ~/.aws:/root/.aws` (or `~/.azure`, `~/.ssh`) and leaving long-lived containers running across test suites.
- **Why It Is a Bad Practice**: Violates least privilege (`INV-023/03` `P09`, `P12`; `INV-016` sandboxing) by exposing host identities to test containers and accumulates stale state and port conflicts.
- **Replace With**: `wsl docker run --rm` (or Testcontainers reaper), synthetic env credentials, and deterministic IaC/snapshot seeding (`BP-06`).

## 5. Production Hardening & Review Checklist

- [ ] Emulator parity tests replay versioned `snapshot.json` recordings from real cloud responses (`BP-01`).
- [ ] Cross-account tests configure explicit `role_arn` fixtures rather than ambient admin permissions (`BP-02`).
- [ ] Custom emulator extensions implement typed lifecycle hooks with explicit init/start/stop phases (`BP-03`).
- [ ] CI documentation specifies Apache-2.0 OSS core vs. commercial Pro EULA tier dependencies (`BP-04`).
- [ ] All emulators bind to `127.0.0.1` on ephemeral ports using synthetic dummy credentials only (`BP-05`).
- [ ] Containers launch with `--rm` (or Testcontainers reaper) and zero `~/.aws`, `~/.azure`, or `~/.ssh` mounts (`BP-06`).
- [ ] Test suites follow the two-tier pyramid (~90% emulator / ~10% TTL-reaped real cloud) (`BP-07`).
- [ ] Harness configs use strict validation (`extra="forbid"`, `SecretStr`, fail-closed loopback guard) (`BP-07`).
- [ ] Unit, parity-validated integration, and real-cloud acceptance stages are clearly separated (`CP-01`).
- [ ] No release gate treats emulator-only green builds as IAM/VPC/quota sign-off (`AP-01`).

## 6. Source Citations

- [`../methodology.md`](../../methodology.md) -- Stage 3 justification rubric and formatting contract.
- `INV-023/03` (`03-local-onprem-testing-and-emulators.md`) -- Primary static analysis (`P01`--`P14`), fidelity matrix, and `localstack/localstack @ 8b9a79f` / `openbao/openbao @ 212185b` citations.
- [`../multi-language-engineering/python-engineering.md`](../../python/core/python-engineering.md) -- Subject C strict config validation (`extra="forbid"`, `SecretStr`).
- [`../multi-language-engineering/c-cpp-and-rust-native.md`](../../c-cpp/core/c-cpp-native.md) -- Subject C native safety and boundary discipline.
- [`../agentic-workflows/rules-hooks-plugins-and-sandboxing.md`](../../agentic/harness-and-plugins/rules-hooks-plugins-and-sandboxing.md) -- `INV-016` loopback/sandbox isolation (`network_access = false` default).
- [`../agentic-workflows/iterative-loops-automation-and-agent-evals.md`](../../agentic/loops-and-evals/iterative-loops-automation-and-agent-evals.md) -- `INV-016` ephemeral container `--rm` cleanup discipline.
