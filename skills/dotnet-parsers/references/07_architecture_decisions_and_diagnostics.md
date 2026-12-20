# 07 - Architecture Decisions, Failure Diagnostics & Fuzzing

Run a brief intake before writing grammars or wire decoders, diagnose common
parser failure modes systematically, and verify every untrusted parser with
property-based and fuzz tests.

## Contents

- [1. Socratic Intake Questions (Before Coding)](#1-socratic-intake-questions-before-coding)
- [2. Minimal MADR ADR + EARS DoS Template](#2-minimal-madr-adr--ears-dos-template)
- [3. Delivery Phases & Hard Stop-Gates](#3-delivery-phases--hard-stop-gates)
- [4. Common Parser Failure Modes](#4-common-parser-failure-modes)
- [5. Property (`FsCheck`) & Fuzz (`SharpFuzz`) Checklist](#5-property-fscheck--fuzz-sharpfuzz-checklist)

## 1. Socratic Intake Questions (Before Coding)

1. **Input shape**: Flat token, recursive text DSL, live non-seekable TCP frame,
   offline file format, zero-copy IPC buffer, or in-memory typed AST stream?
2. **Polyglot targets**: Must one schema target multiple languages (`ANTLR4`
   `.g4`, `FlatBuffers` `.fbs`, `Kaitai` `.ksy`), or is it C#/F# only?
3. **Trust boundary**: Internal/trusted vs external/untrusted (requiring hard
   `maxBytes`, `maxDepth`, `maxDecompressedBytes`, `Verifier`, and fuzzing)?
4. **Native AOT**: Required `<PublishAot>true</PublishAot>` (banning
   `Expression.Compile`, reflection discovery, and `Irony`/`IronMeta`)?
5. **Diagnostics**: Rich positional messages (`Superpower`/`ANTLR4`/`FParsec`)
   or compact boolean/error-code rejection?
6. **Maintenance**: Greenfield `.NET 8-10` or inherited legacy grammar?
7. **Binary specifics**: Bitfields/endianness (`BinarySerializer`/`Kaitai`),
   zero-copy random access (`FlatBuffers`), or streaming framing
   (`SequenceReader` + `BinaryPrimitives`)?
8. **Hygiene**: Zero-copy `Span`/`ReadOnlySequence`, immutable `sealed record`
   ASTs, `internal sealed` helpers, and null-free `Try*`/result returns?

## 2. Minimal MADR ADR + EARS DoS Template

```markdown
# ADR-NNN: Parser Selection (<feature>)
- Status: Proposed | TFM: net8.0 / net9.0 / net10.0 | Domain: <text|binary|template>
- Chosen Option: <library> | Rejected: <alternatives & why>
- Accepted Downsides: <trade-off>

## Bounds (EARS + RFC 2119)
- REQ-01: IF input exceeds <max_bytes>, THEN reject before allocating buffers.
- REQ-02: IF nesting exceeds <max_depth>, THEN abort cleanly (no StackOverflow).
- REQ-03: All binary math MUST use checked long; decompression MUST cap output.
- REQ-04: WHERE input is untrusted, CI MUST run SharpFuzz / FsCheck harnesses.
```

## 3. Delivery Phases & Hard Stop-Gates

`Discover -> Plan -> Implement -> Verify -> Harden -> Sign-Off`

- **GATE-1 (Grammar/Deps)**: Explicit sign-off before adopting legacy/EOL
  parsers (`IronMeta` `net5.0`, `Pegasus`, `Irony`, `Kaitai` on untrusted files),
  `ANTLR4` Java build step, or reflection `CSLY` on AOT targets.
- **GATE-2 (Breaking/Limits)**: Sign-off before breaking wire layout/grammar
  semantics or raising `maxBodyLength`/`maxDepth`/`maxOutputBytes` budgets
  (verify `concurrency * budget` RAM math).
- **GATE-3 (Untrusted Exposure)**: Sign-off before exposing parser endpoints to
  external traffic -- require green fuzz runs and union-vector regression test.
- **Fix-cycle cap**: Max 3 fix cycles for grammar ambiguity or fuzz crashes;
  commit every minimized crash reproducer as a permanent regression test.

## 4. Common Parser Failure Modes

| Symptom | Likely Cause | Fix |
| --- | --- | --- |
| Valid prefix accepts trailing garbage | Missing root end anchor | Add `.Eof()`, `.End()`, `.Before(End)`, `.AtEnd()`, or `.>> eof` |
| `NullReferenceException` at static init (`Sprache`) | Forward field capture | Wrap recursive/forward rules in `Parse.Ref(() => Target)` |
| `if` matches `ifEnabled` | Missing keyword boundary | Add `notFollowedBy` / `Parse.Not(LetterOrDigit)` / `requireDelimiters: true` |
| String literals lose internal spaces (`Sprache`) | `.Token()` inside lexical rule | Move `.Token()` strictly to punctuation and outer non-terminals |
| Cryptic expected-char errors on `Or` | Backtracking merged expectations | Use `.XOr(...)` / `.Commit()` and `.Named("label")` |
| Sudden RAM spike on streaming `Parlot` | Default `MaxBufferedCharacters = int.MaxValue` | Set explicit cap + `.Commit()` after discriminating keyword |
| CPU hang on malformed input | ReDoS or nested `Try(...)` | `RegexOptions.NonBacktracking` + left-factor shared prefixes |
| Negative frame length bypass | `int` overflow in `header + bodyLength` | Check `0 <= body <= max` and use `checked(header + (long)body)` |
| OOM on tiny compressed payload | Unbounded `CopyTo(MemoryStream)` | Chunked `ZLibStream` loop with `maxOutputBytes` & ratio cap |
| `BSG001` warning & AOT crash | `BinarySerializer` < `10.2.0` skew | Pin runtime + source-gen identically at `>= 10.2.0`; warn-as-error |

## 5. Property (`FsCheck`) & Fuzz (`SharpFuzz`) Checklist

- `[+]` **Round-trip (`FsCheck`)**: `Decode(Encode(x)) == x` for all valid DTOs
  and headers, plus `Encode(Decode(golden)) == golden` byte stability.
- `[+]` **Truncation fuzzing**: Slice every golden binary/text input to
  `bytes[..k]` (`0 <= k < len`); assert clean `false` / `InvalidDataException`
  (zero `IndexOutOfRangeException` or `ArgumentOutOfRangeException`).
- `[+]` **Bit-flip fuzzing**: Flip single bits across magic, version, length,
  vtable, union type-ID, and string-length fields.
- `[+]` **Bomb & depth tests**: Synthetic 10 MiB-of-zeros zlib bomb and
  `maxDepth + 1` nested expressions/brackets fail in milliseconds.
- `[+]` **`SharpFuzz` harness**: Wrap `Fuzzer.OutOfProcess.Run(span => ...)`,
  catch *expected* domain exceptions (`InvalidDataException`/`FormatException`),
  and let unexpected exceptions/hangs trigger fuzzer findings.
- `[+]` **AOT smoke run**: Execute golden vectors on the `-p:PublishAot=true`
  native binary whenever Native AOT is declared.
