# DI, Decoration, Compile-Time Graphs & Mediation (.NET 8--10)

## Contents

- [1. Keyed DI & Fail-Fast Options Validation](#1-keyed-di--fail-fast-options-validation)
- [2. `IServiceScopeFactory` & Captive Lifetime Defense](#2-iservicescopefactory--captive-lifetime-defense)
- [3. `Scrutor`: Explicit `Decorate` vs. Reflection `Scan`](#3-scrutor-explicit-decorate-vs-reflection-scan)
- [4. `Pure.DI`: Compile-Time Graphs & Native AOT](#4-puredi-compile-time-graphs--native-aot)
- [5. `MediatR`: Licensing, Requests, Notifications & Pipelines](#5-mediatr-licensing-requests-notifications--pipelines)
- [6. Pipeline Ordering & Clean vs. VSA Trade-Offs](#6-pipeline-ordering--clean-vs-vsa-trade-offs)
- [7. Anti-Patterns & Checklist](#7-anti-patterns--checklist)

## 1. Keyed DI & Fail-Fast Options Validation

Replace ad-hoc dictionary factories and `IServiceProvider` service locators
with `.NET 8+` Keyed DI (`AddKeyedSingleton`/`Scoped`/`Transient` and
`[FromKeyedServices]`):

```csharp
using Microsoft.Extensions.DependencyInjection;

internal interface IPaymentGateway
{
    Task ChargeAsync(decimal amount, CancellationToken ct);
}

internal static class PaymentDi
{
    internal static IServiceCollection AddPayments(this IServiceCollection services)
    {
        services.AddKeyedSingleton<IPaymentGateway, StripeGateway>("stripe");
        services.AddKeyedSingleton<IPaymentGateway, AdyenGateway>("adyen");

        services.AddOptions<WebhookOptions>()
            .BindConfiguration("Webhooks")
            .Validate(
                static o => Uri.TryCreate(o.Endpoint, UriKind.Absolute, out Uri? uri)
                    && uri.Scheme == Uri.UriSchemeHttps,
                "Webhook endpoint must be an absolute HTTPS URI.")
            .ValidateOnStart();

        return services;
    }
}
```

Use source-generated `[OptionsValidator]` (`IValidateOptions<T>`) with
`ValidateOnStart()` so misconfigured deployments fail readiness immediately
under Native AOT with zero reflection. Always validate untrusted lookup keys
against an explicit allowlist and return `400 Bad Request` on unknown keys.

## 2. `IServiceScopeFactory` & Captive Lifetime Defense

Never inject scoped services (`DbContext`, per-request caches, stateful rules
`ISession`) into singletons or `BackgroundService` constructors. Inject
`IServiceScopeFactory` and open an explicit `await using var scope =
scopeFactory.CreateAsyncScope();` per unit of work. Enable
`ValidateScopes = true` and `ValidateOnBuild = true` in Development/CI.

## 3. `Scrutor`: Explicit `Decorate` vs. Reflection `Scan`

| `Scrutor` API | Native AOT Safe | Notes |
| --- | --- | --- |
| `services.Decorate<T, TDecorator>()` | Yes (explicit closed types) | Ideal for caching/logging/retry decorators over explicit interfaces |
| `services.Scan(...)` | No (reflection assembly scan) | Breaks IL trimming and may register unintended internal classes |

Keep decorator ordering explicit and readable: outer decorators wrap inner
decorators in registration order. Avoid `DispatchProxy` in trimmed/AOT builds.

## 4. `Pure.DI`: Compile-Time Graphs & Native AOT

`Pure.DI` is a C# source generator that resolves and emits direct constructor
invocation code at compile time -- zero runtime DI container allocations, zero
reflection, and full graph verification errors at build time.

- **Native AOT**: Ideal for `Minimal API`, CLI, and trimmed services where
  startup latency and binary size matter.
- **gRPC & EF Core**: Expose composition roots via `Pure.DI.MS` integration or
  typed root factories; register scoped `DbContext` lifetimes explicitly and
  dispose per RPC/request.
- **Testing**: Override specific bindings in a test composition partial class
  to swap real gateways with fakes without runtime mocking frameworks.
- **Trade-off**: Extra compile-time generator step and learning curve; adopt
  when AOT, massive object graphs, or build-time DI guarantees pay back the
  investment.

## 5. `MediatR`: Licensing, Requests, Notifications & Pipelines

> **License Notice**: `MediatR` v12.x remains **Apache-2.0**. `MediatR` v13+
> adopts a **commercial license** for enterprises above eligibility thresholds.
> For new OSS or commercial projects avoiding license fees, evaluate source-gen
> `Mediator`, `Wolverine`, or direct DI-injected feature handlers.

Core `MediatR` abstractions:
- `IRequest<TResponse>` + `IRequestHandler<TRequest, TResponse>`: single
  in-process command/query dispatch.
- `INotification` + `INotificationHandler<TNotification>`: in-process pub/sub
  fan-out (note: synchronous in-process, not durable!).
- `IPipelineBehavior<TRequest, TResponse>`: cross-cutting middleware (logging,
  authorization, validation, transaction, performance timing).

## 6. Pipeline Ordering & Clean vs. VSA Trade-Offs

Canonical request pipeline behavior order (outer -> inner):
1. Unhandled exception / correlation logging behavior.
2. Authorization / tenant-isolation behavior.
3. Validation behavior (`FluentValidation` `ValidateAsync` -> short-circuit).
4. Performance/timing warning behavior.
5. Transaction / unit-of-work behavior (commands only).
6. Actual feature handler.

**YAGNI check**: On simple CRUD endpoints, injecting a concrete feature handler
directly into a Minimal API route avoids mediator indirection and makes
"Go to Definition" work instantaneously. Introduce a mediator pipeline only when
multiple cross-cutting behaviors genuinely apply across dozens of requests.

## 7. Anti-Patterns & Checklist

```diff
- // Hidden service locator dependency
- public sealed class CheckoutHandler(IServiceProvider sp)
+ // Explicit keyed constructor dependencies
+ internal sealed class CheckoutHandler(
+     [FromKeyedServices("stripe")] IPaymentGateway stripe,
+     [FromKeyedServices("adyen")] IPaymentGateway adyen)
```

- [ ] Keyed DI replaces manual string-dictionary factories; unknown keys fail closed.
- [ ] Options call `ValidateOnStart()` with `[OptionsValidator]` where AOT is required.
- [ ] No `Scrutor.Scan` or `DispatchProxy` in Native AOT / trimmed projects.
- [ ] Scoped services inside singletons use `IServiceScopeFactory.CreateAsyncScope()`.
- [ ] `MediatR` version and license tier (v12.x Apache-2.0 vs. v13+ commercial) are verified.
- [ ] `CancellationToken` flows through every `IPipelineBehavior<,>` and handler.
