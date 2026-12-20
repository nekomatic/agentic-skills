# 06. Toshiba TMP68301 HAL & Multi-CPU IPC Specification

## Contents

- [1. Boot-Time Address Decoder & On-Chip Peripherals](#1-boot-time-address-decoder--on-chip-peripherals)
- [2. Heterogeneous Multi-CPU Shared RAM & IPC Rules](#2-heterogeneous-multi-cpu-shared-ram--ipc-rules)
- [3. DIP Switch & Feature Selection Matrix](#3-dip-switch--feature-selection-matrix)
- [4. Required HAL & IPC Specification Tables](#4-required-hal--ipc-specification-tables)

## 1. Boot-Time Address Decoder & On-Chip Peripherals

The TMP68301 pairs a 16-bit **Big-Endian** 68HC000 core with relocatable
on-chip peripherals. Always separate **Internal On-Chip Peripherals** from
**External Board Hardware**:

1. **Base Configuration & Chip Selects (`CS0`--`CSn`)**: Trace the Reset
   handler to locate the Base Configuration Register write (relocating internal
   registers) and decode all chip-select boundary and wait-state registers.
2. **3x Serial Channels (UARTs)**: Baud rate (clock + prescaler), framing
   (data/stop/parity), flow control, and RX/TX interrupt behavior.
3. **3x 16-bit Timers**: Clock source, prescaler, reload count converted into
   **exact microseconds/milliseconds**, and mode (periodic vs. one-shot).
4. **16-bit Parallel Interface**: Pin direction masks, active polarity,
   handshaking strobes, and DIP switch inputs.
5. **Interrupt Controller**: Internal and external (`INT0`--`INTn`) sources,
   vector numbers, priority levels (`0`--`7`), and required end-of-ISR acks.

## 2. Heterogeneous Multi-CPU Shared RAM & IPC Rules

1. **Even/Odd Byte-Lane Striding (`UDS`/`LDS`)**: Check whether accesses step
   by `+2` (`0(An), 2(An), 4(An)`) or `+1` (`0(An), 1(An), 2(An)`), and document
   contiguous vs. even-only (`UDS`) vs. odd-only (`LDS`) mapping explicitly.
2. **Endianness & Alignment**: Document byte order for every 16-bit and 32-bit
   field in Shared RAM and serial packets.
3. **Atomicity, Locks & Memory Ordering**: Document the **exact chronological
   read/write sequence** for every mailbox transaction (for example: acquire
   lock with atomic test-and-set -> write payload -> write barrier -> write
   Command ID to trigger peer CPU). Record every `TAS` instruction and hardware
   semaphore register.

## 3. DIP Switch & Feature Selection Matrix

For every configuration switch or jumper, record: **Physical Source** (port/MMIO
+ bitmask), **Electrical Polarity** (Active-Low `0=ON` vs. Active-High `1=ON`),
**Sampling Lifecycle** (cold boot, reset, or runtime poll + debounce), and
**Behavioral Impact** (features, timings, protocol modes).

## 4. Required HAL & IPC Specification Tables

1. **Physical Memory Map & Chip Select Table**: `Start | End | Bus Width | Device / Purpose | Access Rules`.
2. **External MMIO Register & Side-Effect Table**: `Address | Width | R/W | Bitfield Breakdown | Read/Write HW Side Effects`.
3. **Shared RAM Mailbox Layout Table**: `Logical Offset | Physical Address Formula (with Stride) | Size | Endianness | Field Name | Concurrency Rule`.
4. **Mailbox & Serial Protocol State Table**: Commands, payloads, acks, timeouts,
   error recovery, and chronological barrier sequences.
