# Template: TMP68301 HAL & Dual-CPU Memory Map Spec

## 1. Physical Memory Map & Chip Selects

| Start | End | Bus Width | Device / Purpose | Access Rules |
| --- | --- | --- | --- | --- |
| `0x000000` | `0x0003FF` | 16-bit | Exception Vector Table | Supervisor R/W |
| `0x000400` | `0x01FFFF` | 16-bit | Local Work SRAM | R/W |
| `0x00200000` | `0x0023FFFF` | 16-bit | Program ROM | R/O |
| `0x00D00000` | `0x00D00FFF` | 8-bit (`LDS`) | Shared IC-14 DPRAM (Node B view) | R/W (semaphore gated) |
| `0x00FFFC00` | `0x00FFFFFF` | 16-bit | TMP68301 Internal Peripherals | Supervisor R/W |

## 2. Shared RAM Mailbox Layout (Strided Example)

| Logical Offset | Physical Formula | Size | Endianness | Field | Concurrency Rule |
| --- | --- | --- | --- | --- | --- |
| `+0x00` | `BASE + (0x00 * 2)` | 1 B | n/a | Lock flag | Atomic test-and-set acquire |
| `+0x01` | `BASE + (0x01 * 2)` | 1 B | n/a | Command ID | Write AFTER payload + barrier |
| `+0x02` | `BASE + (0x02 * 2)` | 2 B | Big-Endian | Payload length | Bounded `<= max_frame_len` |

## 3. DIP Switch Matrix

| Switch | Source & Mask | Polarity | Sampling | Behavioral Impact |
| --- | --- | --- | --- | --- |
| `SW1-0` | `PIO_IN` bit `0` (`0x01`) | Active-Low (`0=ON`) | Cold boot once | Selects normal vs. service mode |
