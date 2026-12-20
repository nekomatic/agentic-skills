# 05. Bytecode VMs, Load-Time Verification & NaN-Boxing

## Contents

- [1. Stack vs. Register Bytecode VMs vs. JIT/AOT](#1-stack-vs-register-bytecode-vms-vs-jitaot)
- [2. Load-Time Verification & Masked Ordinals](#2-load-time-verification--masked-ordinals)
- [3. Computed-Goto Dispatch + Portable Fallback](#3-computed-goto-dispatch--portable-fallback)
- [4. NaN-Boxing & Quiet-NaN Canonicalization](#4-nan-boxing--quiet-nan-canonicalization)
- [5. Checklist](#5-checklist)

## 1. Stack vs. Register Bytecode VMs vs. JIT/AOT

| Tier | Strengths | Trade-Offs / Safety Surface | Best Fit |
| --- | --- | --- | --- |
| **Stack VM** | Compact 1-byte opcodes, tiny interpreter | More `PUSH`/`POP` ops; check stack depth overflow | Closed embedded scripting, DSLs |
| **Typed Register VM** | Fewer dispatches, unboxed numeric banks, clean verifier | Wider instruction fields; mask register ordinals | Portable ML/DSP hosts across CPU/GPU/NPU |
| **JIT/AOT Native** | Peak throughput, strong sandboxing, zero decode loop | Higher compile-time & backend complexity | Latency-sensitive plugins, multi-tenant sandboxes |

Emit **target-isolated executable variants** per CPU/GPU/NPU ISA instead of
mixing target assumptions inside shared portable IR.

## 2. Load-Time Verification & Masked Ordinals

Treat every serialized bytecode module as **untrusted input**:

1. Validate header magic, format version, section offsets, constant-pool
   indices, operand types, jump targets, and register-frame watermarks **once
   at load time**.
2. Fail closed with an explicit error status on unknown/reserved opcodes.
3. Mask register ordinals against a power-of-two bank mask inside the dispatch
   loop as defense-in-depth (`regs[raw_ordinal & REG_BANK_MASK]`).
4. Bounds-check every stack push on stack VMs.

## 3. Computed-Goto Dispatch + Portable Fallback

On GCC/Clang, use a **256-entry padded jump table** indexed by opcode byte
(`uint8_t`) so dispatch avoids range checks and gives each opcode its own branch
predictor slot. Route every unassigned byte to one fail-closed `op_invalid:`
label. Always maintain a standard `switch (op)` fallback for MSVC, Wasm, and
strict ANSI-C targets.

## 4. NaN-Boxing & Quiet-NaN Canonicalization

Use 8-byte NaN-boxing **only** on 64-bit platforms with `<= 48`-bit user-space
addresses where unboxing `double` values yields measured profiling wins. Avoid
it on top-byte-tagged hardware (`ARM MTE` / wide pointers) or when typed
register banks already avoid boxing.

**Mandatory hardening**:

1. **Canonicalize every untrusted NaN** from FFI, deserialization, or bit casts
   to **one fixed quiet-NaN constant** (`0x7FF8000000000000ULL`) before boxing
   so external payloads cannot spoof `nil`, booleans, or object pointers.
2. **Use `memcpy` punning** (never union type-punning or strict-aliasing
   violations).
3. Assert `sizeof(Value) == 8` and pointer-width bounds at compile time.

## 5. Checklist

- `[+]` Load-time verifier + dispatch-time bank masking + fail-closed opcodes.
- `[+]` 256-entry padded computed-goto table with portable `switch` fallback.
- `[+]` Quiet-NaN canonicalization with `memcpy` punning on all external floats.
