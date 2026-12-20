# Validation: `FluentValidation`, `Validot` & Guard Clauses

## Contents

- [1. Choosing the Right Validation Mechanism](#1-choosing-the-right-validation-mechanism)
- [2. `FluentValidation`: Sync/Async Rules & DI](#2-fluentvalidation-syncasync-rules--di)
- [3. `FluentValidation`: ASP.NET & Testing Notes](#3-fluentvalidation-aspnet--testing-notes)
- [4. `Validot`: Zero-Allocation Specification Trees](#4-validot-zero-allocation-specification-trees)
- [5. Guard Clauses & `CallerArgumentExpression`](#5-guard-clauses--callerargumentexpression)
- [6. Anti-Patterns & Checklist](#6-anti-patterns--checklist)

## 1. Choosing the Right Validation Mechanism

| Mechanism | Allocations | Async I/O Rules | Native AOT | Best Fit |
| --- | --- | --- | --- | --- |
| Built-in `.NET 10` `AddValidation` | Low (source-gen) | No | Yes | Standard Minimal API DataAnnotations |
| `FluentValidation` | Moderate | Yes (`MustAsync`) | Check registration (avoid reflection scan) | Rich business rules, cross-field/DB checks, MediatR pipelines |
| `Validot` | Near-zero (precompiled spec) | No | Good (static specs) | High-throughput sync validation, i18n error keys |
| `CommunityToolkit.Diagnostics.Guard` / BCL `ThrowIf*` | Zero on happy path | No | Yes | Programmer precondition / invariant assertions |

Never mix `Guard` exceptions for routine user `400` validation errors; return
structured errors (`ValidationResult`, `ErrorOr<T>`, or `ProblemDetails`).

## 2. `FluentValidation`: Sync/Async Rules & DI

Define validators as `internal sealed class FooValidator : AbstractValidator<Foo>`.
Keep `CascadeMode` explicit where short-circuiting matters.

```csharp
using FluentValidation;

internal sealed record RegisterUserRequest(string Email, string DisplayName, int Age);

internal sealed class RegisterUserValidator : AbstractValidator<RegisterUserRequest>
{
    public RegisterUserValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty()
            .MaximumLength(254)
            .EmailAddress();

        RuleFor(x => x.DisplayName)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(x => x.Age)
            .InclusiveBetween(18, 120);
    }
}
```

Async rules:
- Use `MustAsync(async (val, ct) => ...)` **only** for checks that truly need
  I/O (e.g., uniqueness probe) and always forward `CancellationToken`.
- When a validator contains async rules, **always** call `ValidateAsync(cmd, ct)`
  -- calling synchronous `Validate(cmd)` throws `AsyncValidatorInvokedSynchronouslyException`.
- Register explicitly (`services.AddScoped<IValidator<T>, TValidator>()`) for
  Native AOT compatibility instead of reflection assembly scanning.

## 3. `FluentValidation`: ASP.NET & Testing Notes

- Automatic ASP.NET Core MVC integration (`FluentValidation.AspNetCore`) is
  deprecated because MVC validation pipelines are synchronous. Invoke
  `ValidateAsync` explicitly inside Minimal API endpoint filters, handlers, or
  mediator pipeline behaviors, returning `TypedResults.ValidationProblem(...)`.
- Beware of **unbounded async DB calls** inside validators executed in parallel
  loops -- check uniqueness safely and keep DB unique constraints as the real
  source of truth against TOCTOU races.
- Unit test with `FluentValidation.TestHelper` (`TestValidate` /
  `TestValidateAsync` + `ShouldHaveValidationErrorFor`).

## 4. `Validot`: Zero-Allocation Specification Trees

`Validot` compiles reusable `Specification<T>` delegates once into a thread-safe
`Validator<T>` holder with precomputed paths and error templates, avoiding
per-request expression/message allocations.

```csharp
using Validot;

internal sealed record SignupPayload(string Email, int Seats);

internal static class SignupSpecs
{
    private static readonly Specification<string> EmailSpec = s => s
        .NotEmpty().WithMessage("Email is required.")
        .Email().WithMessage("Email format is invalid.")
        .MaxLength(254).WithMessage("Email must be 254 characters or fewer.");

    private static readonly Specification<SignupPayload> PayloadSpec = s => s
        .Member(m => m.Email, EmailSpec)
        .Member(m => m.Seats, n => n.GreaterThan(0).WithMessage("Seats must be positive."));

    internal static readonly IValidator<SignupPayload> Validator =
        Validot.Validator.Factory.Create(PayloadSpec);
}
```

Key benefits:
- Thread-safe singleton reuse (`Validator.Factory.Create(...)`).
- Supports nested models, collections (`AsCollection`), translation dictionaries
  (`WithTranslation`), and fast boolean checks (`IsValid(model)`).
- Best suited for synchronous CPU-only validation where GC pressure matters.

## 5. Guard Clauses & `CallerArgumentExpression`

Use `Guard` (`CommunityToolkit.Diagnostics`) or built-in `.NET 8+` BCL guards
(`ArgumentNullException.ThrowIfNull`, `ArgumentException.ThrowIfNullOrWhiteSpace`,
`ArgumentOutOfRangeException.ThrowIfNegativeOrZero`,
`ArgumentOutOfRangeException.ThrowIfGreaterThan`) at internal/library API edges
for programmer-error preconditions.

```csharp
using CommunityToolkit.Diagnostics;

internal static class DiscountGuards
{
    internal static decimal Apply(decimal subtotal, decimal rate)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(subtotal);
        Guard.IsInRange(rate, 0m, 1m);
        return subtotal * (1m - rate);
    }
}
```

Prefer BCL `ThrowIf*` helpers when zero extra package dependency is needed;
reach for `CommunityToolkit.Diagnostics.Guard` when richer collection/span/range
checks (`HasSizeGreaterThan`, `IsBetween`, `ThrowHelper` cold-path methods) add
clarity. Cold-path `ThrowHelper` methods keep hot-path methods small enough to
inline.

## 6. Anti-Patterns & Checklist

- [ ] No calling `validator.Validate(...)` on a validator with `MustAsync` rules.
- [ ] No relying solely on async uniqueness validators without a DB UNIQUE constraint.
- [ ] Explicit DI registration used instead of assembly scanning when Native AOT is enabled.
- [ ] `Validot` `IValidator<T>` instances are created once and reused as singletons.
- [ ] Guard clauses throw standard argument exceptions for programmer bugs, never for routine user form validation.
