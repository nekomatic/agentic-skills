# 04 - Binary Spans, Kaitai Struct & FlatBuffers

Use built-in `BinaryPrimitives` + `ReadOnlySequence<byte>` /
`SequenceReader<byte>` for live wire framing, **FlatBuffers** for zero-copy
cross-language IPC, and **Kaitai Struct** strictly for offline file-format
dissection and reverse engineering.

## Contents

- [1. `BinaryPrimitives` & `ReadOnlySequence<byte>`](#1-binaryprimitives--readonlysequencebyte)
- [2. Kaitai Struct (`.ksy`), Per-File Licenses & `ProcessZlib`](#2-kaitai-struct-ksy-per-file-licenses--processzlib)
- [3. FlatBuffers Zero-Copy Tables & `FlatBufferBuilder`](#3-flatbuffers-zero-copy-tables--flatbufferbuilder)
- [4. Mandatory FlatBuffers `Verifier` & L753 Stride Bug](#4-mandatory-flatbuffers-verifier--l753-stride-bug)

## 1. `BinaryPrimitives` & `ReadOnlySequence<byte>`

- Always specify explicit endianness (`TryReadBigEndian` /
  `ReadUInt32LittleEndian` / `WriteInt32BigEndian`). Never rely on host
  endianness or `BitConverter`.
- Read fragmented `PipeReader` buffers via `SequenceReader<byte>` over
  `ReadOnlySequence<byte>` without copying into contiguous `byte[]` arrays.
- Validate `0 <= bodyLength <= maxBodyLength` and compute total frame length
  with **`checked(HeaderSize + (long)bodyLength)`** **before** slicing.
- For small outbound headers, write into `stackalloc byte[HeaderSize]` via
  `BinaryPrimitives` to avoid heap allocations.
- See `examples/binary_framed_packet/` for a complete zero-copy codec skeleton.

## 2. Kaitai Struct (`.ksy`), Per-File Licenses & `ProcessZlib`

`kaitai_struct_csharp_runtime` (MIT, `netstandard2.0`) and
`kaitai_struct_formats` (**194 `.ksy` specs across 25 categories**, e.g.
`archive/`, `executable/`, `image/`, `media/`, `network/`, `filesystem/`) decode
unaligned bitfields (`ReadBitsIntBe`, `AlignToByte`) and standard binary files
across 12+ languages.

Critical operational rules:
- **Per-file license check**: `kaitai_struct_formats` does **NOT** share a
  single repo-wide license. Inspect `meta.license` inside **every** `.ksy` file
  before importing (many are `CC0-1.0`, others vary).
- **Offline only**: Never attach `KaitaiStream` directly to live sockets or
  unbounded streams. Buffer into a size-capped `MemoryStream` first.
- **Confirmed `ProcessZlib` Bomb (`KaitaiStream.cs` L680-L708)**: Upstream
  manually strips zlib headers without a minimum-length guard (`data.Length >=
  zlibHeader + zlibFooter`) and executes `ds.CopyTo(target)` into an unbounded
  `MemoryStream`. **Never call `ProcessZlib` on untrusted data** -- replace it
  with a chunked `ZLibStream` loop capped at `maxOutputBytes` (see
  `06_security_dos_bounds_and_antipatterns.md`).
- Add `valid:` constraints inside `.ksy` specs or enforce outer caps whenever
  a rule uses `size: payload_len`.

## 3. FlatBuffers Zero-Copy Tables & `FlatBufferBuilder`

`FlatBuffers` (Apache-2.0, `netstandard2.0;2.1;net8.0`) reads structured tables
directly from a `ByteBuffer` without object-graph deserialization allocations.

- Define an explicit 4-character `file_identifier` (e.g., `file_identifier "TMLY";`)
  in every `.fbs` schema so verifiers reject wrong buffer types immediately.
- Use `struct` only for fixed-size immutable scalar layouts; use `table` for
  fields that may evolve or be omitted.
- Build buffers **bottom-up** (create strings, vectors, and nested tables before
  calling `Start<Table>`), and write vectors in reverse index order.
- Pin `flatc` compiler version in CI to match `Google.FlatBuffers`.
- Use `FinishSizePrefixed<Table>Buffer` when delimiting sequential messages on
  a TCP or pipe stream.
- Reuse `FlatBufferBuilder` instances per worker with `builder.Clear()` to avoid
  repeated backing-array allocations.

## 4. Mandatory FlatBuffers `Verifier` & L753 Stride Bug

**Never** call `GetRootAs<T>(new ByteBuffer(untrusted))` without running
`Verifier.VerifyBuffer(...)` first:

```csharp
using Google.FlatBuffers;

internal static class SafeFlatBufferGuard
{
    public static bool TryVerify(
        byte[] raw,
        int maxBytes,
        string fileId,
        Verifier.VerifyObjectFunction verifyRoot,
        out ByteBuffer buffer)
    {
        buffer = new ByteBuffer([]);
        if (raw.Length == 0 || raw.Length > maxBytes)
            return false;

        var bb = new ByteBuffer(raw);
        var options = new VerifierOptions
        {
            MaxDepth = 64,
            MaxTables = 100_000,
            CheckNestedFlatBuffers = true,
            CheckAlignment = true
        };

        if (!new Verifier(bb, options).VerifyBuffer(fileId, sizePrefixed: false, verifyRoot))
            return false;

        buffer = bb;
        return true;
    }
}
```

> **Confirmed Upstream Defect (`FlatBufferVerify.cs` L753)**: In upstream C#
> FlatBuffers, `VerifyVectorOfUnion` reads 1-byte union type IDs with stride
> `SIZE_U_OFFSET` (`4`) instead of stride `SIZE_BYTE` (`1`):
> `typeIdStart + i * SIZE_U_OFFSET`. Verify whether your pinned NuGet version
> contains the fix, and **always** ship a CI regression test with multi-element
> mixed union vectors (including an intentionally corrupted second element).
> Also add truncation fuzzing (`raw[..k]` for `0 <= k < raw.Length`) and
> single-byte bit-flip tests confirming `VerifyBuffer` returns `false` without
> throwing `IndexOutOfRangeException`.
