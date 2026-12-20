# <Feature / Service> Requirements (`EARS` + `RFC 2119`)

- **Target Runtime**: `.NET 8 / 9 / 10`
- **Status**: Draft | Approved
- **Verification**: `xUnit` / `WebApplicationFactory` / `ArchUnitNET` / CI Gate

## Ubiquitous Requirements

- **REQ-U01**: The `<system>` **MUST** `<invariant>`.

## Event-Driven Requirements (`WHEN`)

- **REQ-E01**: **WHEN** `<trigger>`, the `<system>` **MUST** `<response>`.

## State-Driven Requirements (`WHILE`)

- **REQ-S01**: **WHILE** `<state>`, the `<system>` **MUST** `<response>`.

## Optional Feature Requirements (`WHERE`)

- **REQ-O01**: **WHERE** `<feature flag / mode>`, the `<system>` **MUST** `<response>`.

## Unwanted Behavior Requirements (`IF...THEN`)

- **REQ-X01**: **IF** `<error / attack / limit exceeded>`, **THEN** the `<system>` **MUST** `<safe failure response>`.

## Complex Requirements (Chained)

- **REQ-C01**: **WHERE** `<feature>`, **WHILE** `<state>`, **WHEN** `<trigger>`, the `<system>` **SHOULD** `<bounded response>`.
