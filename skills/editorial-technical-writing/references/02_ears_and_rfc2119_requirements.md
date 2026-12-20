# 02. EARS Requirements Syntax & RFC 2119 Keywords

## Contents

- [1. The 5 Canonical EARS Templates](#1-the-5-canonical-ears-templates)
- [2. Complex Clause Ordering](#2-complex-clause-ordering)
- [3. RFC 2119 Normative Definitions](#3-rfc-2119-normative-definitions)
- [4. Canonical `.NET 8--10` Examples & Test Mapping](#4-canonical-net-8--10-examples--test-mapping)
- [5. Pass 2 Verification Checklist](#5-pass-2-verification-checklist)

## 1. The 5 Canonical EARS Templates

| Pattern | Keyword | Canonical Shape |
| --- | --- | --- |
| Ubiquitous | *(none)* | The `<system>` **MUST** `<response>`. |
| Event-Driven | `WHEN` | **WHEN** `<trigger>`, the `<system>` **MUST** `<response>`. |
| State-Driven | `WHILE` | **WHILE** `<state>`, the `<system>` **MUST** `<response>`. |
| Optional Feature | `WHERE` | **WHERE** `<feature enabled>`, the `<system>` **MUST** `<response>`. |
| Unwanted Behavior | `IF...THEN` | **IF** `<condition>`, **THEN** the `<system>` **MUST** `<response>`. |

## 2. Complex Clause Ordering

Place preconditions in one fixed, machine-parseable order:

```text
[WHERE <optional feature>,] [WHILE <state>,] [WHEN <trigger> | IF <unwanted condition>, THEN]
The <system/component> MUST|MUST NOT|SHOULD|MAY <measurable response>.
```

## 3. RFC 2119 Normative Definitions

- `MUST` / `REQUIRED` / `SHALL`: Absolute requirement.
- `MUST NOT` / `SHALL NOT`: Absolute prohibition.
- `SHOULD` / `RECOMMENDED`: Strong default; valid reasons may justify exceptions.
- `SHOULD NOT` / `NOT RECOMMENDED`: Avoid unless trade-offs are documented.
- `MAY` / `OPTIONAL`: Truly optional choice.

## 4. Canonical `.NET 8--10` Examples & Test Mapping

| ID | Pattern | Clause | Maps To |
| --- | --- | --- | --- |
| `REQ-01` | Ubiquitous | The API gateway **MUST** enforce HTTPS on all public endpoints. | `ArchUnitNET` / CI gate |
| `REQ-02` | Event-Driven | **WHEN** a client submits an expired JWT, the API **MUST** return HTTP `401 Unauthorized`. | `xUnit` / `WebApplicationFactory` |
| `REQ-03` | State-Driven | **WHILE** the circuit breaker is open, the `HttpClient` resilience handler **MUST** reject calls immediately. | `FakeTimeProvider` / `Polly` test |
| `REQ-04` | Optional Feature | **WHERE** Redis backplane mode is enabled, the SignalR hub **MUST** broadcast group messages across nodes. | Integration feature test |
| `REQ-05` | Unwanted Behavior | **IF** a gRPC frame exceeds `4 MB`, **THEN** the server **MUST** abort the call with `StatusCode.ResourceExhausted`. | Boundary negative test |
| `REQ-06` | Complex | **WHERE** tenant caching is enabled, **WHILE** in degraded mode, **WHEN** a cache miss occurs, the service **SHOULD** serve stale data for up to `60 seconds`. | Chaos / resilience test |

## 5. Pass 2 Verification Checklist

- `[ ]` Zero ambiguous `"should support"`, `"gracefully"`, or `"fast"` phrases.
- `[ ]` One verifiable behavior and one `EARS` pattern per clause.
- `[ ]` Uppercase `RFC 2119` keywords used intentionally.
- `[ ]` Every limit, status code, and timeout states a concrete number and unit.
