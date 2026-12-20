# Clean-Room Spec Example: Mailbox Command Handshake

> Iron-Curtain Verified: zero CPU registers, flags, assembly mnemonics, or
> reverse-engineering tool identifiers.

## 1. Purpose
Defines the observable sender-to-receiver handshake for submitting a fixed-size
command packet through shared dual-port memory.

## 2. Logical Packet Layout

| Logical Offset | Width | Endianness | Field | Valid Values |
| --- | --- | --- | --- | --- |
| `0` | 1 byte | n/a | `state_flag` | `0x00` (Idle), `0x01` (Pending), `0x02` (Ack) |
| `1` | 1 byte | n/a | `command_id` | `0x10`--`0x7F` |
| `2` | 2 bytes | Big-Endian | `payload_len` | `0`--`32` |
| `4` | 32 bytes | Raw bytes | `payload` | Command-specific |

## 3. Chronological Write Sequence (Mandatory Ordering)

1. Sender reads `state_flag`; proceed only when equal to `0x00` (Idle).
2. Sender writes `payload_len` and `payload[0..payload_len-1]`.
3. Sender issues a **write memory barrier**.
4. Sender writes `command_id`.
5. Sender issues a **write memory barrier**.
6. Sender writes `state_flag = 0x01` (Pending) and asserts the peer interrupt
   strobe.
7. If `state_flag` does not become `0x02` (Ack) within `50 ms`, sender aborts
   with `MailboxTimeoutError` and logs the command ID.
