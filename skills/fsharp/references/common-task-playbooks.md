# Common F# Task Playbooks

Short decision sketches showing how to combine references inside this skill for
recurring F# 8/9/10 tasks on `.NET 8 / 9 / 10`.

## Contents

- [Playbook 1: Validate an HTTP DTO and Return All Field Errors](#playbook-1-validate-an-http-dto-and-return-all-field-errors)
- [Playbook 2: Build a Hardened Giraffe or Falco Endpoint](#playbook-2-build-a-hardened-giraffe-or-falco-endpoint)
- [Playbook 3: Orchestrate Async I/O with Early Error Exit](#playbook-3-orchestrate-async-io-with-early-error-exit)
- [Playbook 4: Multi-Target `net8.0` to `net10.0` with Strict Nullness](#playbook-4-multi-target-net80-to-net100-with-strict-nullness)
- [Playbook 5: Expose an F# Core Library to C# Consumers](#playbook-5-expose-an-f-core-library-to-c-consumers)
- [Playbook 6: Model Hardware Numerics & Physical Units Safely](#playbook-6-model-hardware-numerics--physical-units-safely)

## Playbook 1: Validate an HTTP DTO and Return All Field Errors

1. Read `01_core_railway_ces_and_validation.md` and `02_types_nullness_voption_and_numerics.md`.
2. Accept DTO fields as nullable (`string | null`) under `<Nullable>enable</Nullable>`,
   converting immediately via `Option.ofNull` / `ValueOption.ofNull`.
3. Validate independent fields with applicative `validation { let! ... and! ... }`
   so callers receive every error in one `400`/`422` response.
4. For large batch imports (hundreds or thousands of rows), accumulate errors in a
   local `ResizeArray` and freeze to an array at the end rather than `errs @ more`.
5. Pair with `examples/railway_validation_ce/`.

## Playbook 2: Build a Hardened Giraffe or Falco Endpoint

1. Read `04_web_giraffe_and_falco_pipelines.md` and `05_interop_fsi_style_and_hardening.md`.
2. Choose Giraffe (`>=>`, `choose`, `warbler`) for composable Kleisli pipelines or
   Falco (`HttpContext -> Task`) for lean direct endpoint mapping.
3. Wire dependencies at startup with `ValidateOnBuild = true` (zero
   `ctx.GetService<'T>` calls).
4. Place fail-closed auth/CSRF handlers (`403`) *after* `UseAuthentication()` and
   `UseAuthorization()`.
5. Enforce Kestrel `MaxRequestBodySize`, use `RegexOptions.NonBacktracking` (or
   explicit timeout), canonicalize decoded `%2F` paths, stream JSON via
   `SerializeToStreamAsync` with pinned `JsonFSharpOptions`, and emit fixed canonical
   `406` error bodies.
6. If publishing with `PublishAot=true`, avoid `Giraffe.EndpointRouting` `MakeTuple`
   reflection.
7. Pair with `examples/giraffe_web_api/`.

## Playbook 3: Orchestrate Async I/O with Early Error Exit

1. Read `03_async_taskresult_and_statemachines.md` and `02_types_nullness_voption_and_numerics.md`.
2. Default to `FsToolkit.ErrorHandling`'s `taskResult {}` (`ResumableStateMachine`)
   and thread `CancellationToken` explicitly through every async call.
3. Wrap nullable `.Value` / base64url GUID / `TryParse` steps in explicit `HasValue`
   or `tryToGuid` helpers returning `Result` or `voption`.
4. Avoid `Async.StartAsTask <-> Async.AwaitTask` bouncing; bridge cold `Async<'T>`
   once at the outermost boundary only.
5. Pair with `examples/taskresult_statemachine/`.

## Playbook 4: Multi-Target `net8.0` to `net10.0` with Strict Nullness

1. Read `02_types_nullness_voption_and_numerics.md` and `05_interop_fsi_style_and_hardening.md`.
2. Set `<TargetFrameworks>net8.0;net9.0;net10.0</TargetFrameworks>`,
   `<Nullable>enable</Nullable>`, `<WarningLevel>5</WarningLevel>`,
   `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`, and
   `<WarnOn>FS0052</WarnOn>`.
3. Isolate `#if NET9_0_OR_GREATER` `| null` compatibility aliases in one internal
   module so domain files stay free of conditional compilation noise.
4. Keep `Unchecked.defaultof<'T>` out of domain code (only immediate `byref`/`out`
   interop wrappers).

## Playbook 5: Expose an F# Core Library to C# Consumers

1. Read `05_interop_fsi_style_and_hardening.md` and `06_architecture_decisions_and_delivery.md`.
2. Walk the 6-question intake in `06_architecture_decisions_and_delivery.md` and
   record the interop contract in `assets/adr-template.md`.
3. Add `.fsi` signature files to every public module and mark internal helpers
   `internal` / `private`.
4. Expose `[<Extension>]` static classes (`services.Add...`, `app.Use...`),
   `Task<'T>`, `IReadOnlyList<'T>`, uncurried tupled methods, and plain DTO records.
5. Quarantine infix operators (`<!>`, `<*>`, `>>=`) inside an opt-in `.Operator`
   namespace.

## Playbook 6: Model Hardware Numerics & Physical Units Safely

1. Read `02_types_nullness_voption_and_numerics.md`.
2. Wrap distinct binary/fixed-point encodings (`F8E4M3Fn`, `F8E4M3Fnuz`, `Q15`) in
   `[<Struct>]` single-case DUs with `private` constructors and smart constructors
   returning `Result` or `voption`.
3. Attach `[<Measure>]` units (`ms`, `hz`, currencies, sample counts) to eliminate
   dimensional mix-ups at compile time with zero runtime cost.
4. Widen and clamp intermediate integer arithmetic (`int a + int b`) inside helpers
   to prevent silent overflow.
5. Monitor `<WarnOn>FS0052</WarnOn>` and avoid `voption` over large (>24-byte)
   structs on copy-heavy call paths.
