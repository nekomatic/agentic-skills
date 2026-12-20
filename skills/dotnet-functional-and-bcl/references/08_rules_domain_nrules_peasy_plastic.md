# Business Rules & Domain Engines: `NRules`, `Peasy` & `Plastic`

## Contents

- [1. Selection Matrix](#1-selection-matrix)
- [2. `NRules`: Forward-Chaining Rete DSL](#2-nrules-forward-chaining-rete-dsl)
- [3. `NRules`: Working Memory, DI Lifetimes & Testing](#3-nrules-working-memory-di-lifetimes--testing)
- [4. `Peasy`: Middle-Tier Services, Commands & Rules](#4-peasy-middle-tier-services-commands--rules)
- [5. `Plastic`: Command Validation & Rollback Pipelines](#5-plastic-command-validation--rollback-pipelines)
- [6. Anti-Patterns & Checklist](#6-anti-patterns--checklist)

## 1. Selection Matrix

| Approach | Paradigm | Best Fit | Avoid When |
| --- | --- | --- | --- |
| Plain C# `switch` / specs | Direct procedural / FP | < 10 stable business rules | Rules multiply across dynamic fact graphs |
| `NRules` (MIT) | Rete forward-chaining rules engine | Complex interrelated pricing, eligibility, fraud, or policy graphs firing reactively over many facts | Simple sequential CRUD validation |
| `Peasy` (MIT) | Middle-tier service + command + rule base | Classic layered business services separating `ServiceBase`, `CommandBase`, and async `RuleBase` | Thin Minimal APIs with simple handlers |
| `Plastic` (MIT) | Command validation + rollback pipeline | Multi-step sequential workflows requiring explicit precondition validation and compensating rollback | Distributed cross-service sagas (use durable workflows instead) |

## 2. `NRules`: Forward-Chaining Rete DSL

Install minimal packages per layer: `NRules.Fluent` (domain rules),
`NRules.Runtime` + `NRules.Integration.DependencyInjection` (host),
`NRules.Testing` (tests), `NRules.Json` (JSON rule serialization).

Rule structure:
- Subclass `NRules.Fluent.Dsl.Rule` and override `Define()`.
- Keep `When()` expressions strictly **pure and deterministic** (zero I/O, zero
  fact mutations).
- Notify the Rete network explicitly on mutations inside `Then()` using
  `ctx.Update(fact)`, `ctx.Insert(fact)`, `ctx.Retract(fact)`, or `ctx.Yield(...)`
  (auto-retracts when the matching condition stops holding).
- Use `[Priority(int)]` and `[Repeatability(RuleRepeatability.NonRepeatable)]`
  to prevent infinite re-firing loops when updating matched facts.
- Use `.Exists<T>()`, `.Not<T>()`, and `.Query(...)` with `.Collect()` to
  aggregate sets without firing once per element.

*(Note: The `NRules` fluent expression DSL captures uninitialized local
variables inside `When`/`Then` expression trees. Confine any library-mandated
pattern variables strictly inside `Define()`, never dereference them outside the
lambdas, and keep `null!`/`default!` out of your own domain models and services.)*

## 3. `NRules`: Working Memory, DI Lifetimes & Testing

- **`ISessionFactory` is thread-safe and expensive**: compile rules **once** at
  startup and register as a **Singleton**.
- **`ISession` is stateful and NOT thread-safe**: resolve a fresh `ISession` per
  request or unit of work (**Scoped/Transient**).
- Never inject scoped/transient services into a `Rule` constructor -- resolve
  dependencies inside `Define()` via `Dependency().Resolve(...)` and invoke
  them **only** inside `Then()`, never inside `When()`.
- Test rules in isolation with `RulesTestFixture` (`NRules.Testing`), verifying
  `Verify(x => x.Rule<TRule>().Fired())` and verifying non-firing negative
  cases.

## 4. `Peasy`: Middle-Tier Services, Commands & Rules

`Peasy` structures business logic around three explicit types:
- **`RuleBase` / `IRule`**: Small single-responsibility validation rules with
  `OnValidateAsync()` calling `Invalidate("...")` on failure and optional
  `IfValidThenValidate` chaining for dependent rules.
- **`CommandBase<T>`**: Encapsulates one business operation (`GetRulesAsync`,
  `OnExecuteAsync`) returning an `ExecutionResult<T>` containing success flag,
  value, and accumulated validation errors.
- **`ServiceBase<T, TKey>`**: Reusable CRUD/domain service base coordinating
  commands, rules, and data-proxy persistence cleanly across UI/API hosts.

Key design tips:
- Keep async rules pure reads (pass `CancellationToken` through your data proxy).
- Avoid putting database transactions directly inside individual `RuleBase`
  classes.
- Prefer explicit `ErrorOr<T>`/`Result<T>` in new greenfield Minimal APIs if
  your team does not need `Peasy`'s middle-tier base class hierarchy.

## 5. `Plastic`: Command Validation & Rollback Pipelines

`Plastic` organizes sequential multi-step workflows around commands exposing
precondition validation (`Validate`), execution (`Execute`), and optional
compensating undo (`Rollback`) when a later step in the pipeline fails.

Guidelines for hardened usage:
- **Avoid `public T Result { get; protected set; } = default!;`** in custom base
  classes; expose a nullable/optional result or explicit `TryGetResult(out T)`
  instead so callers cannot read uninitialized state.
- Make `Rollback()` idempotent and log compensation failures loudly (never
  swallow exceptions in empty `catch` blocks).
- Remember that in-process rollback is **not** durable across process crashes.
  For cross-service money/inventory integrity, pair with an outbox or durable
  workflow engine.

## 6. Anti-Patterns & Checklist

| Anti-Pattern | Risk | Fix |
| --- | --- | --- |
| Sharing `NRules` `ISession` as singleton | Race corruption across requests | Singleton `ISessionFactory`, scoped `ISession` |
| Mutating facts inside `When()` or skipping `ctx.Update()` | Broken Rete index / stale rules | Pure `When()`, explicit `ctx.Update()` in `Then()` |
| Missing `NonRepeatable` on self-updating rule | Infinite rule-firing loop | Guard predicate (`!order.IsDiscountApplied`) + `NonRepeatable` |
| Relying on in-process `Plastic` rollback across HTTP/DB crash | Partial committed side effects | Use transactional outbox or durable workflow |

- [ ] Plain C# `switch`/specs ruled out before adopting a full rules engine.
- [ ] `NRules` `ISessionFactory` is singleton; `ISession` is scoped per unit of work.
- [ ] Rule `When()` predicates are pure and deterministic (no I/O, no mutations).
- [ ] Compensation/rollback paths are idempotent and emit structured logs on failure.
