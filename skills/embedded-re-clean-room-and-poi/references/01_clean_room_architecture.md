# 01. Clean-Room Firmware & HAL Architecture

## Contents

- [1. Clean-Room Isolation Mandate](#1-clean-room-isolation-mandate)
- [2. Three-Layer Decoupled Architecture](#2-three-layer-decoupled-architecture)
- [3. Verification, Traceability & `[CCR-xxx]`](#3-verification-traceability--ccr-xxx)

## 1. Clean-Room Isolation Mandate

- **Strictly forbidden**: Never read, search, or access legacy assembly source
  files, `.temp/` dirty-room scratchpads, raw Ghidra exports, or unredacted
  errata dossiers. Halt immediately on any quarantine breach (assembly code or
  68000 register names in inputs).
- **Allowed inputs**: Verified **Clean-Room Functional & HAL Specification**
  and user-provided target language/platform guidelines only.

## 2. Three-Layer Decoupled Architecture

### Layer 1: Hardware Abstraction Layer (HAL) & Board Support
- `SerialPort`: framing, non-blocking TX/RX queues, error callbacks.
- `HardwareTimer`: periodic callbacks, one-shot deadlines.
- `ParallelIo` & `DipSwitchReader`: debounced bitflags, typed config structs.
- `InterruptGuard` / `CriticalSection`: RAII scoped interrupt masking.
- `Watchdog` & `MmioRegister<T>`: explicit `volatile`/atomic semantics and
  side-effect documentation.

### Layer 2: Inter-Processor Communication (IPC) & ProtocolCodec
- **Bus-Stride & Endianness Adapter**: Isolate odd/even byte-lane striding
  (`base + 2*n`) and Big-Endian serialization behind safe accessors.
- **Memory Ordering & Synchronization**: Enforce explicit compiler/memory
  barriers and atomic lock acquisition sequences mandated by the spec.
- **Packet Parsers**: Deterministic state-machine parsers and CRC/checksum
  validators with zero raw buffer overflows.

### Layer 3: High-Level Domain Logic & State Machines
- Strongly typed enums, structs, and fixed-point/ranged integers preserving
  exact wrap-around or saturation rules.
- Table-driven or enum-dispatched state machines matching spec diagrams.
- Pure, deterministic functions depending only on HAL traits so 100% of domain
  logic compiles and tests on a host PC without hardware.

## 3. Verification, Traceability & `[CCR-xxx]`

1. Annotate types/transitions with spec sections (`// Implements Spec 3.2`).
2. Build a host-runnable behavioral test suite using mock Layer 1 HAL and
   simulated Layer 2 shared-RAM buffers covering every boundary, DIP switch
   combination, timeout recovery, and protocol edge case.
3. Never guess missing addresses, bitmasks, or timing constants -- halt that
   path and emit a formal **`[CCR-xxx]`** Clarification Request.
