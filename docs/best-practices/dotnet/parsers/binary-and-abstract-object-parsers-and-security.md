# Binary & Abstract-Object Parsers, AST Transpilation & Security

- **Domain**: `parsers-and-grammars`
- **Target Scope**: `.NET 8`, `.NET 9`, `.NET 10` (strictly `<= .NET 10`; older upstream TFMs noted honestly)
- **Side**: Server-Side & Client-Side C# / Network Protocols / IPC / Compilers
- **Justification Rubric**: [5-Pillar Methodology](../../methodology.md)
- **Primary Evidence**: `INV-009/03`, `INV-009/04`, `INV-007/04`

## 1. Context & When to Apply

Apply this guidance whenever parsing **binary wire formats, file formats,
network frames, arbitrary object/event streams, or AST sequences** in C#
(`.NET 8`--`.NET 10`). Binary and abstract parsers sit directly on untrusted
network and file-upload boundaries, where integer overflows, length-prefix OOMs,
decompression bombs, stride bugs, and unbounded memo tables create high-severity
vulnerabilities.

## 2. Decision & Justification Matrix ([+] vs. [ ] vs. [-])

| ID | Status | Practice / Pattern | Primary Pillars Driving Rating | Evidence |
| --- | --- | --- | --- | --- |
| `BP-01` | `[+]` | Use `SequenceReader<byte>` + `BinaryPrimitives` with `checked` length math & max-frame caps for network framing | Performance, Security, AOT | `INV-009/03` P09 (`SuperSocket` hardened) |
| `BP-02` | `[+]` | Run `BinarySerializer.SourceGeneration` (`IIncrementalGenerator`) for Native AOT declarative binary packets | AOT, Maintainability, Security | `INV-009/03` P07, P08 (`net10.0`) |
| `BP-03` | `[+]` | Use `Pidgin` `Parser<TToken, T>` or C# 11--14 list patterns for typed event/token/AST streams | Performance, AOT, Correctness | `INV-009/04` P04, P08 |
| `BP-04` | `[+]` | Separate parsing -> typed IR -> semantic validator -> target emitter with bounded depth & `SharpFuzz` testing | Security, Correctness, Maintainability | `INV-009/04` P03, P09, Checklist |
| `CP-01` | `[ ]` | `FlatBuffers` zero-copy `.fbs` readers **only with explicit `Verifier`** (audited for vector-of-union bug) | Performance, Security, Ops | `INV-009/03` P04--P06 (`FlatBufferVerify.cs` L753) |
| `CP-02` | `[ ]` | `Kaitai Struct` (`.ksy` -> C# + 12 langs) for offline file forensics/reverse engineering | Maintainability, Security, Performance | `INV-009/03` P01--P03 (`KaitaiStream.cs`) |
| `CP-03` | `[ ]` | `IronMeta` OMeta PEG over arbitrary `TInput` for prototyping left-recursive object grammars | Maintainability, Security, AOT | `INV-009/04` P01, P02 (`kulibali/ironmeta`) |
| `AP-01` | `[-]` | Unbounded decompression (`KaitaiStream.ProcessZlib` `CopyTo(MemoryStream)`) without output cap | Security, Memory | `INV-009/03` P10 (`KaitaiStream.cs` L680-L708) |
| `AP-02` | `[-]` | Unchecked `_headerSize + bodyLength` arithmetic & missing max-frame cap | Security, Correctness | `INV-009/03` P09, P10 (`FixedHeaderPipelineFilter.cs` L69) |
| `AP-03` | `[-]` | Reading untrusted `FlatBuffers` without verification or ignoring `VerifyVectorOfUnion` stride-4 defect | Security, Correctness | `INV-009/03` P06, P10 (`FlatBufferVerify.cs` L753) |
| `AP-04` | `[-]` | Unbounded packrat `memo_table` / `Memoizer<T>` buffering on untrusted streams | Security, Memory | `INV-009/04` P02 (`MatchState.cs`, `Memoizer.cs`) |

## 3. Recommended Best Practices ([+]) & Conditional Patterns ([ ])

### `[+]` BP-01: Frame Live Network Streams with `SequenceReader<byte>` & `checked` Bounds
- **Why Best Practice**:
  - *Correctness/Concurrency*: Works across fragmented multi-segment `ReadOnlySequence<byte>` pipe buffers without requiring seekable `Stream`s.
  - *Security*: `checked` length math and an explicit `maxBodyLength` prevent integer wrap-around (`_headerSize + bodyLength < 0`) and single-packet OOM attacks.
  - *Performance/Memory*: Zero-copy slicing with explicit endianness via `BinaryPrimitives.ReadUInt32BigEndian`.
  - *Maintainability/AOT*: 100% BCL, zero reflection, zero third-party dependency, fully Native AOT-safe.
  - *Ops/Licensing/Cost*: MIT (`dotnet/runtime`), zero external package churn.
- **Why Not Alternatives**: `BinaryReader` requires seekable/contiguous buffers and allocates per field; `KaitaiStream` cannot stream partial TCP frames without buffering everything first.

```csharp
using System.Buffers;
using System.Buffers.Binary;

public static bool TryReadFrame(
    ref ReadOnlySequence<byte> buffer, int maxBodyLength, out ReadOnlySequence<byte> payload)
{
    payload = default;
    var reader = new SequenceReader<byte>(buffer);
    if (!reader.TryReadBigEndian(out int bodyLength)) return false;
    if (bodyLength < 0 || bodyLength > maxBodyLength)
        throw new InvalidDataException($"Frame length {bodyLength} exceeds limit {maxBodyLength}.");

    long totalLength = checked(sizeof(int) + (long)bodyLength);
    if (buffer.Length < totalLength) return false;

    payload = buffer.Slice(sizeof(int), bodyLength);
    buffer = buffer.Slice(totalLength);
    return true;
}
```

### `[+]` BP-02: Pair Declarative Binary Attributes with `IIncrementalGenerator` for AOT
- **Why Best Practice**:
  - *Correctness/Concurrency*: Keeps field order, bit length, endianness, and subtype tags co-located on C# packet contracts (`BinarySerializer` v10.2.1 targeting `net10.0`).
  - *Security*: `BoundedStream` isolates substreams so malformed nested payloads cannot read past parent chunk boundaries; validate all decoded length fields.
  - *Performance/Memory*: Source-generated type registries eliminate startup reflection scanning.
  - *Maintainability/AOT*: `<IsAotCompatible>true</IsAotCompatible>` via `BinarySerializer.SourceGeneration` (`BSG001` diagnostic keeps generator versions aligned).
  - *Ops/Licensing/Cost*: MIT-licensed (`jefffhaynes/BinarySerializer`), active `.NET 10` target.
- **Why Not Alternatives**: Reflection-only binary serializers fail under Native AOT trimming (`IL2026`/`IL3050`) and hide layout errors until runtime.

### `[+]` BP-03: Parse Typed Event/Token/AST Streams with `Pidgin` or C# List Patterns
- **Why Best Practice**:
  - *Correctness/Concurrency*: Type-safe matching over `ReadOnlySpan<TToken>`, `IReadOnlyList<DomainEvent>`, or `ImmutableArray<Node>` avoids fragile string re-serialization.
  - *Security*: Non-backtracking span matching guarantees bounded execution with zero dynamic code evaluation.
  - *Performance/Memory*: C# 11--14 list patterns compile to direct length/index checks (zero alloc); `Pidgin` streams `ITokenStream<TToken>` using `PooledList`.
  - *Maintainability/AOT*: 100% Native AOT-safe with clean compiler exhaustiveness diagnostics.
  - *Ops/Licensing/Cost*: Zero dependency for list patterns; MIT for `Pidgin` (monitor upstream EOL `net7.0` TFM).
- **Why Not Alternatives**: Re-serializing structured events to JSON just to match sequences wastes CPU/memory; `IronMeta` requires an external build step and stops at `net5.0`.

```csharp
public enum EvKind { Open, Write, Commit, Abort }
public readonly record struct DomainEv(EvKind Kind, int Bytes);

public static int MatchCommittedBytes(ReadOnlySpan<DomainEv> events) => events switch
{
    [{ Kind: EvKind.Open }, .. var middle, { Kind: EvKind.Commit }] => SumWrites(middle),
    _ => -1
};

private static int SumWrites(ReadOnlySpan<DomainEv> middle)
{
    int total = 0;
    foreach (var ev in middle) if (ev.Kind == EvKind.Write) total = checked(total + ev.Bytes);
    return total;
}
```

### `[+]` BP-04: Isolate Multi-Pass Parsing/Transpilation with Bounds & Fuzzing
- **Why Best Practice**:
  - *Correctness/Concurrency*: Isolating Lex/Parse -> Typed IR -> Validator -> Emitter prevents half-emitted outputs when syntax or semantics fail.
  - *Security*: Explicit `maxDepth`, `EnsureSufficientExecutionStack()`, and **SharpFuzz** / **FsCheck** fuzzing catch crashes on adversarial inputs before production.
  - *Performance/Memory*: Streaming/bounded passes keep peak working sets predictable.
  - *Maintainability/AOT*: Clear IR contract allows targeting multiple outputs (C#, HLSL, VB, TypeScript, SQL) cleanly.
  - *Ops/Licensing/Cost*: Automated fuzzing in CI prevents costly zero-day parser outages.
- **Why Not Alternatives**: Emitting target code inside grammar callbacks couples syntax to I/O, leaks partial artifacts on errors, and skips semantic validation.

```csharp
public static long DecompressBounded(Stream compressed, long maxOutputBytes)
{
    using var zlib = new System.IO.Compression.ZLibStream(compressed, System.IO.Compression.CompressionMode.Decompress, leaveOpen: true);
    var buf = new byte[8192];
    long total = 0;
    int read;
    while ((read = zlib.Read(buf)) > 0)
    {
        total = checked(total + read);
        if (total > maxOutputBytes) throw new InvalidDataException("Decompressed payload exceeded limit.");
    }
    return total;
}
```

### `[ ]` CP-01: `FlatBuffers` Zero-Copy `.fbs` Readers with Explicit `Verifier`
- **Apply Only When**: Low-latency IPC, games, or shared-memory/mmap payloads requiring zero-copy random access across multiple languages (C# + 15+ targets).
- **Do NOT Apply When**: Untrusted public inputs **without** calling `Verifier`, or union-vector schemas without patching/testing the `FlatBufferVerify.cs` L753 stride bug.
- **Why Conditional**:
  - *Performance*: Zero-copy vtable reads over `ByteBuffer` (and `Span<T>` under `ENABLE_SPAN_T && UNSAFE_BYTEBUFFER`).
  - *Security*: `Verifier` checks bounds/depth/alignment/overflow, BUT is opt-in and has an upstream stride-4 defect on 1-byte union type IDs (`INV-009/03` P06).

### `[ ]` CP-02: `Kaitai Struct` (`.ksy` -> C# + 12+ Languages)
- **Apply Only When**: Offline file forensics, reverse engineering, or cross-language format documentation (PNG/ELF/ZIP/PCAP) where generated C# covers trusted/sandboxed files.
- **Do NOT Apply When**: High-throughput live sockets (requires seeking `Stream`), low-alloc hot paths, or untrusted zlib-compressed inputs without wrapping `ProcessZlib`.
- **Why Conditional**:
  - *Maintainability/Ops*: Unmatched multi-language format catalog (194 `.ksy` specs, MIT runtime + per-file format licenses such as `CC0-1.0`).
  - *Security/Performance*: `KaitaiStream` allocates `byte[]` via `BinaryReader` and lacks a decompression output cap (`INV-009/03` P02, P10).

### `[ ]` CP-03: `IronMeta` OMeta PEG over Arbitrary `TInput`
- **Apply Only When**: Studying or prototyping left-recursive OMeta PEG grammars over arbitrary in-memory C# objects in offline/non-AOT tools.
- **Do NOT Apply When**: Production `.NET 8`--`.NET 10` services, untrusted inputs, or Native AOT targets.
- **Why Conditional**:
  - *Maintainability*: Expressive generic `Matcher<TInput, TResult>` with Warth-style seed-growing left recursion.
  - *Security/Ops*: Upstream targets older `net48;netcoreapp3.1;net5.0`, embeds arbitrary C# actions, and exposes unbounded 3-level `memo_table` (`INV-009/04` P01, P02).

## 4. Non-Best-Practices & Anti-Patterns ([-])

### `[-]` AP-01: Unbounded `DeflateStream.CopyTo(MemoryStream)` Decompression Bombs
- **What It Looks Like**: Calling `DeflateStream.CopyTo(MemoryStream)` directly on untrusted binary chunks (found in `KaitaiStream.cs` L680-L708 `ProcessZlib`, cited in `INV-009/03` P10).
- **Why It Is a Bad Practice**: A tiny 42 KB zip/zlib bomb expands to gigabytes of RAM, causing immediate OOM denial-of-service (Security/Memory).
- **Replace With**: Read in fixed chunks tracking `total <= maxOutputBytes` (`BP-04` `DecompressBounded`).

### `[-]` AP-02: Unchecked Length Arithmetic (`_headerSize + bodyLength`)
- **What It Looks Like**: Computing frame size as `_headerSize + bodyLength` without `checked` or upper bounds (found in `FixedHeaderPipelineFilter.cs` L69, cited in `INV-009/03` P09/P10).
- **Why It Is a Bad Practice**: Crafted headers near `int.MaxValue` wrap negative, bypassing buffer guards or triggering massive array allocations (Security/Correctness).
- **Replace With**: `long` / `checked` math plus explicit `bodyLength >= 0 && bodyLength <= maxBodyLength` validation (`BP-01`).

### `[-]` AP-03: Skipping `Verifier` on Untrusted `FlatBuffers` (or Ignoring L753 Stride Bug)
- **What It Looks Like**: Constructing `GetRootAsMonster(new ByteBuffer(untrustedBytes))` directly without running `Verifier`, or relying unpatched on `VerifyVectorOfUnion` (found in `FlatBufferVerify.cs` L753: uses `SIZE_U_OFFSET` stride 4 instead of `SIZE_BYTE` 1, cited in `INV-009/03` P06/P10).
- **Why It Is a Bad Practice**: Corrupted vtable/vector offsets cause out-of-bounds reads, infinite loops, or crashes on untrusted payloads (Security/Correctness).
- **Replace With**: Always run `Verifier` on untrusted buffers and explicitly test/guard union-vector validation (`CP-01`).

### `[-]` AP-04: Unbounded Packrat `memo_table` & `Memoizer<T>` Buffering
- **What It Looks Like**: Storing every `(rule, expansion, index)` tuple in an unbounded nested dictionary and buffering entire `IEnumerable<T>` inputs in `List<T>` (`IronMeta` `MatchState.cs` L21-L29, `Memoizer.cs` L35-L41, cited in `INV-009/04` P02).
- **Why It Is a Bad Practice**: Exhausts server RAM proportionally to `inputLength * ruleCount` on adversarial streams (Security/Memory).
- **Replace With**: Enforce stream-length caps, memo-entry limits, or use streaming `SequenceReader<byte>` / `Pidgin` non-backtracking combinators (`BP-01`, `BP-03`).

## 5. Production Hardening & Review Checklist

- [ ] All binary length prefixes use `checked` arithmetic and validate `0 <= length <= maxAllowed` before allocation.
- [ ] All decompression paths (`ZLibStream` / `DeflateStream` / `GZipStream`) enforce strict max output-byte caps.
- [ ] Network framing uses `SequenceReader<byte>` + `BinaryPrimitives` with explicit endianness.
- [ ] Untrusted `FlatBuffers` payloads always pass `Verifier` before reading fields (with union-vector regression test).
- [ ] Declarative binary POCOs enable `BinarySerializer.SourceGeneration` for Native AOT.
- [ ] Recursive AST/object parsers enforce explicit `maxDepth` + `EnsureSufficientExecutionStack()`.
- [ ] Untrusted binary and abstract parsers are fuzzed continuously with **SharpFuzz** / **FsCheck**.

## 6. Source Citations

- Methodology: [`../methodology.md`](../../methodology.md)
- Binary Format Parser Generators: `INV-009/03`
- Abstract Object Parsers & Transpilation: `INV-009/04`
- C# Transpilers & Cross-Target Compilation: `INV-007/04`
